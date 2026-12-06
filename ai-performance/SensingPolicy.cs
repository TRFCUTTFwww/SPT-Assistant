namespace Local.AiPerformance;

public sealed class Settings {
    public bool Enabled { get; set; } = true;
    public int FullSpeedBots { get; set; } = 16;
    public float ProtectedDistance { get; set; } = 180;
    public float FarDistance { get; set; } = 350;
    public float DistantInterval { get; set; } = .2f;
    public float FarInterval { get; set; } = .5f;
    public float CombatGraceSeconds { get; set; } = 12;
    public float SpawnGraceSeconds { get; set; } = 10;

    public void Validate() {
        static void Range(float value, float min, float max, string name) {
            if (!float.IsFinite(value) || value < min || value > max)
                throw new ArgumentException($"{name} must be between {min} and {max}.");
        }
        if (FullSpeedBots < 1 || FullSpeedBots > 256) throw new ArgumentException("FullSpeedBots must be between 1 and 256.");
        Range(ProtectedDistance, 80, 1000, nameof(ProtectedDistance));
        Range(FarDistance, ProtectedDistance, 2000, nameof(FarDistance));
        Range(DistantInterval, .05f, .5f, nameof(DistantInterval));
        Range(FarInterval, DistantInterval, 1, nameof(FarInterval));
        Range(CombatGraceSeconds, 5, 60, nameof(CombatGraceSeconds));
        Range(SpawnGraceSeconds, 5, 60, nameof(SpawnGraceSeconds));
    }
}

public static class SensingPolicy {
    public static float Interval(Settings settings, int botCount, bool priority, bool special,
        bool fighting, double now, double created, double lastCombat, float distanceSquared) {
        if (!settings.Enabled || botCount <= settings.FullSpeedBots || priority || special || fighting ||
            now - created < settings.SpawnGraceSeconds || now - lastCombat < settings.CombatGraceSeconds ||
            !float.IsFinite(distanceSquared) || distanceSquared <= settings.ProtectedDistance * settings.ProtectedDistance)
            return 0;
        return distanceSquared >= settings.FarDistance * settings.FarDistance ? settings.FarInterval : settings.DistantInterval;
    }
}

// Only the visual sensor is gated. Movement, firing, hearing and the AI task
// manager continue normally. Preserve the sensor's elapsed time across skips.
public sealed class SensingGate {
    readonly double phase;
    double due = double.NaN, previousTime = double.NaN;
    float pending;
    public bool HasPending => pending > 0;
    public SensingGate(ulong identity) {
        identity ^= identity >> 33;
        identity *= 0xff51afd7ed558ccdUL;
        identity ^= identity >> 33;
        phase = .1 + .9 * (identity % 1009) / 1008d;
    }
    public bool Allow(double now, float interval, ref float deltaTime) {
        if (!double.IsFinite(now) || !float.IsFinite(deltaTime) || deltaTime < 0) { Reset(); return true; }
        if (now < previousTime) Reset();
        previousTime = now;
        pending = Math.Min(2f, pending + deltaTime);
        if (interval <= 0 || !float.IsFinite(interval)) {
            deltaTime = pending;
            pending = 0;
            due = double.NaN;
            return true;
        }
        if (double.IsNaN(due)) due = now + interval * phase;
        if (now + .000001 < due) return false;
        deltaTime = pending;
        pending = 0;
        // Keep phases stable; missed slots do not cause catch-up scan bursts.
        due += (Math.Floor(Math.Max(0, now - due) / interval) + 1) * interval;
        return true;
    }
    public void Reset() { pending = 0; due = previousTime = double.NaN; }
}
