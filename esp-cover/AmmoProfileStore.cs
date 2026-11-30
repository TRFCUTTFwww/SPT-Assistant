using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SqliteDb = LocalGearMail.SqliteSnapshots.Db;

namespace LocalSpt5Esp;

internal sealed record AmmoPlan(bool GlobalEnabled, List<AmmoRule> Items)
{
    public int Version { get; init; } = 2;
    internal Dictionary<string, AmmoRule> Validate()
    {
        if (Version != 2 || Items == null) throw new InvalidDataException("不支持的子弹方案版本。");
        return AmmoTuningRules.Validate(Items);
    }
}

// Shares the existing Windows SQLite implementation with profile backup storage.
internal sealed class AmmoProfileStore
{
    readonly string path;
    internal AmmoProfileStore(string path)
    {
        this.path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var db = Open();
        using (var check = db.Prepare("PRAGMA user_version"))
            if (check.Row() && check.Int(0) > 1) throw new InvalidDataException("子弹方案数据库来自较新版本。");
        db.Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; " +
            "CREATE TABLE IF NOT EXISTS ammo_profiles(name TEXT PRIMARY KEY,updated TEXT NOT NULL,body BLOB NOT NULL); " +
            "CREATE TABLE IF NOT EXISTS ammo_working(id INTEGER PRIMARY KEY CHECK(id=1),name TEXT NOT NULL,body BLOB NOT NULL); PRAGMA user_version=1;");
    }
    SqliteDb Open() => new(path);
    static byte[] Encode(AmmoPlan plan) { _ = plan.Validate(); return JsonSerializer.SerializeToUtf8Bytes(plan); }
    static AmmoPlan Decode(byte[] body)
    {
        var plan = JsonSerializer.Deserialize<AmmoPlan>(body) ?? throw new InvalidDataException("子弹方案为空。");
        _ = plan.Validate(); return plan;
    }
    internal (string Name, AmmoPlan Plan)? Working()
    {
        using var db = Open(); using var q = db.Prepare("SELECT name,body FROM ammo_working WHERE id=1");
        return q.Row() ? (q.String(0), Decode(q.Bytes(1))) : null;
    }
    internal string[] Names()
    {
        using var db = Open(); using var q = db.Prepare("SELECT name FROM ammo_profiles ORDER BY name COLLATE NOCASE");
        var names = new List<string>(); while (q.Row()) names.Add(q.String(0)); return names.ToArray();
    }
    internal AmmoPlan Read(string name)
    {
        using var db = Open(); using var q = db.Prepare("SELECT body FROM ammo_profiles WHERE name=?");
        q.Text(1, name); if (!q.Row()) throw new ArgumentException("所选子弹方案不存在。");
        return Decode(q.Bytes(0));
    }
    internal void SaveWorking(string name, AmmoPlan plan)
    {
        var body = Encode(plan); using var db = Open(); PutWorking(db, name, body);
    }
    internal void SaveNamed(string name, AmmoPlan plan)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.IndexOf('\0') >= 0) throw new ArgumentException("请输入有效的方案名称。");
        var body = Encode(plan); using var db = Open(); db.Exec("BEGIN IMMEDIATE");
        try
        {
            using (var q = db.Prepare("INSERT INTO ammo_profiles(name,updated,body) VALUES(?,?,?) ON CONFLICT(name) DO UPDATE SET updated=excluded.updated,body=excluded.body"))
            { q.Text(1, name); q.Text(2, DateTime.UtcNow.ToString("O")); q.Blob(3, body); q.Done(); }
            PutWorking(db, name, body); db.Exec("COMMIT");
        }
        catch { db.Exec("ROLLBACK"); throw; }
    }
    static void PutWorking(SqliteDb db, string name, byte[] body)
    {
        using var q = db.Prepare("INSERT INTO ammo_working(id,name,body) VALUES(1,?,?) ON CONFLICT(id) DO UPDATE SET name=excluded.name,body=excluded.body");
        q.Text(1, name); q.Blob(2, body); q.Done();
    }
}
