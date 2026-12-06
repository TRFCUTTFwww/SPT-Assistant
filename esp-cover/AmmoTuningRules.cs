using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LocalSpt5Esp;

internal enum AmmoAudience { Global, Player, Ai }

[JsonConverter(typeof(AmmoNumberConverter))]
internal readonly record struct AmmoNumber(string Text)
{
    internal float Native => float.Parse(Text, NumberStyles.Float, CultureInfo.InvariantCulture);
    internal bool Valid => float.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value);
    internal string ShiftedText(int power)
    {
        string raw = Text.Trim(); int index = raw.IndexOfAny(['e', 'E']);
        string mantissa = index < 0 ? raw : raw[..index];
        BigInteger exponent = index < 0 ? 0 : BigInteger.Parse(raw[(index + 1)..], CultureInfo.InvariantCulture);
        exponent += power;
        return exponent.IsZero ? mantissa : mantissa + "e" + exponent.ToString(CultureInfo.InvariantCulture);
    }
    internal static AmmoNumber Parse(string text, int power = 0)
    {
        var value = new AmmoNumber(text.Trim());
        if (power != 0) value = new(value.ShiftedText(power));
        if (!value.Valid) throw new ArgumentException("请输入数值。游戏字段使用有限浮点数，支持 Int32 和 Int64 输入。");
        return value;
    }
    public static implicit operator AmmoNumber(int value) => new(value.ToString(CultureInfo.InvariantCulture));
    public static implicit operator AmmoNumber(long value) => new(value.ToString(CultureInfo.InvariantCulture));
    public static implicit operator AmmoNumber(float value) => new(value.ToString("R", CultureInfo.InvariantCulture));
    public static implicit operator AmmoNumber(double value) => new(value.ToString("R", CultureInfo.InvariantCulture));
}

internal sealed class AmmoNumberConverter : JsonConverter<AmmoNumber>
{
    public AmmoNumberConverter() { }
    public override AmmoNumber Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return AmmoNumber.Parse(reader.GetString()!);
        using var value = JsonDocument.ParseValue(ref reader);
        return AmmoNumber.Parse(value.RootElement.GetRawText());
    }
    public override void Write(Utf8JsonWriter writer, AmmoNumber value, JsonSerializerOptions options) => writer.WriteStringValue(value.Text);
}

internal sealed record AmmoValues(bool Enabled = true, AmmoNumber? Damage = null, AmmoNumber? Penetration = null, AmmoNumber? Ricochet = null)
{
    internal bool HasValues => Damage.HasValue || Penetration.HasValue || Ricochet.HasValue;
}

internal readonly record struct AmmoPreview(float Damage, float Penetration, float Ricochet, bool Modified)
{
    internal string CompactStats => FormattableString.Invariant($"伤 {Damage:G9} / 穿 {Penetration:G9} / 跳弹 {(double)Ricochet * 100:G6}%") + (Modified ? " !" : "");
}

internal sealed record AmmoRule(string Id, AmmoValues? Global = null, AmmoValues? Player = null, AmmoValues? Ai = null)
{
    internal AmmoValues? For(AmmoAudience scope) => scope switch
    {
        AmmoAudience.Player => Player, AmmoAudience.Ai => Ai, _ => Global
    };
    internal AmmoRule With(AmmoAudience scope, AmmoValues? values) => scope switch
    {
        AmmoAudience.Player => this with { Player = values },
        AmmoAudience.Ai => this with { Ai = values },
        _ => this with { Global = values }
    };
    internal bool Empty => Global == null && Player == null && Ai == null;
}

internal static class AmmoTuningRules
{
    internal static bool TemplateId(string? id) => id is { Length: 24 } && id.All(Uri.IsHexDigit);
    internal static bool Valid(AmmoValues values) =>
        Value(values.Damage) && Value(values.Penetration) && Value(values.Ricochet);
    static bool Value(AmmoNumber? value) => !value.HasValue || value.Value.Valid;

    internal static Dictionary<string, AmmoRule> Validate(IEnumerable<AmmoRule> rows)
    {
        var result = new Dictionary<string, AmmoRule>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row == null || !TemplateId(row.Id) ||
                new[] { row.Global, row.Player, row.Ai }.Any(value => value != null && !Valid(value)))
                throw new ArgumentException("子弹设置含无效模板或数值。");
            if (!result.TryAdd(row.Id, row)) throw new ArgumentException("子弹设置含重复模板。");
        }
        return result;
    }

    // A victim-specific scope overrides its filled-in fields; blanks inherit enabled global/native values.
    internal static AmmoValues Resolve(AmmoRule rule, AmmoAudience? target, bool globalEnabled = true)
    {
        var global = globalEnabled && rule.Global is { Enabled: true } all ? all : null;
        var specific = target is AmmoAudience.Player or AmmoAudience.Ai && rule.For(target.Value) is { Enabled: true } own ? own : null;
        return new(Damage: specific?.Damage ?? global?.Damage,
            Penetration: specific?.Penetration ?? global?.Penetration,
            Ricochet: specific?.Ricochet ?? global?.Ricochet);
    }

    internal static AmmoPreview Preview(AmmoRule rule, AmmoAudience? target, bool globalEnabled,
        float damage, float penetration, float ricochet)
    {
        var values = Resolve(rule, target, globalEnabled);
        return new(values.Damage?.Native ?? damage, values.Penetration?.Native ?? penetration,
            values.Ricochet?.Native ?? ricochet, values.HasValues);
    }

    // Preserve native travel/fragment attenuation when replacing a full-strength impact value.
    internal static float Retarget(float current, float reference, float desired, float fallbackRatio = 1)
    {
        double ratio = reference != 0 && float.IsFinite(current) && float.IsFinite(reference)
            ? (double)current / reference : fallbackRatio;
        double result = desired * ratio;
        return double.IsFinite(result) && result >= -float.MaxValue && result <= float.MaxValue ? (float)result : desired;
    }

    internal static int Grade(float penetration) => !float.IsFinite(penetration) ? 0 : (int)Math.Clamp(penetration / 10, 0, 6);

    internal sealed record Round(string Id, string Caliber, string Kind, float Damage, float Penetration, float Ricochet, int Projectiles)
    {
        internal int Grade => AmmoTuningRules.Grade(Penetration);
    }

    internal static Round[] ReadCatalog(JsonElement database)
    {
        var rows = new List<Round>();
        foreach (var entry in database.EnumerateObject())
        {
            var item = entry.Value;
            if (!TemplateId(entry.Name) || !item.TryGetProperty("_type", out var type) || !type.ValueEquals("Item") ||
                !item.TryGetProperty("_props", out var props) || !props.TryGetProperty("Caliber", out var caliber) ||
                caliber.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(caliber.GetString()) ||
                !Number(props, "Damage", out float damage) || !Number(props, "PenetrationPower", out float penetration) ||
                props.TryGetProperty("HasGrenaderComponent", out var grenade) && grenade.ValueKind == JsonValueKind.True)
                continue;
            string kind = props.TryGetProperty("ammoType", out var ammoType) ? ammoType.GetString() ?? "bullet" : "bullet";
            if (kind.Equals("grenade", StringComparison.OrdinalIgnoreCase)) continue;
            Number(props, "RicochetChance", out float ricochet);
            Number(props, "buckshotBullets", out float pellets);
            if (pellets <= 0) Number(props, "ProjectileCount", out pellets);
            rows.Add(new(entry.Name, caliber.GetString()!, kind, damage, penetration, ricochet, (int)Math.Clamp(pellets, 1, 100)));
        }
        return rows.OrderBy(round => round.Caliber, StringComparer.Ordinal).ThenByDescending(round => round.Penetration).ThenBy(round => round.Id, StringComparer.Ordinal).ToArray();
    }

    static bool Number(JsonElement props, string key, out float value)
    {
        value = 0;
        return props.TryGetProperty(key, out var number) && number.ValueKind == JsonValueKind.Number && number.TryGetSingle(out value) && float.IsFinite(value) && value >= 0;
    }
}
