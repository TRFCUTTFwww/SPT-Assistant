using Local.AiPerformance;

int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
var settings = new Settings();
settings.Validate();
float Interval(int bots = 40, bool priority = false, bool special = false, bool fighting = false,
    double now = 100, double created = 0, double lastCombat = double.NegativeInfinity, float distance = 400) =>
    SensingPolicy.Interval(settings, bots, priority, special, fighting, now, created, lastCombat, distance * distance);
Check(Interval(bots: 16) == 0, "normal bot count stays native");
Check(Interval(priority: true) == 0, "nearest budget stays native");
Check(Interval(distance: 180) == 0, "protection radius includes boundary");
Check(Interval(distance: 181) == .2f, "mid-range sensing interval");
Check(Interval(distance: 350) == .5f, "far sensing interval");
Check(Interval(special: true) == 0, "snipers, BTR and human group protected");
Check(Interval(fighting: true) == 0, "combat resumes immediately");
Check(Interval(lastCombat: 89) == 0, "recent combat grace");
Check(Interval(lastCombat: 87) > 0, "combat grace expires");
Check(Interval(created: 95) == 0, "newly spawned AI grace");
Check(Interval(distance: float.NaN) == 0, "invalid coordinates fail open");
settings.Enabled = false;
Check(Interval() == 0, "disabled limiter stays native");
settings.Enabled = true;
settings.FarInterval = float.NaN;
bool rejected = false;
try { settings.Validate(); } catch (ArgumentException) { rejected = true; }
Check(rejected, "invalid intervals rejected");
settings = new Settings();

var gate = new SensingGate(17);
double input = 0, output = 0;
int allowed = 0;
for (int i = 0; i < 600; i++) {
    float dt = 1f / 60;
    input += dt;
    if (gate.Allow(i / 60d, .5f, ref dt)) { output += dt; allowed++; }
}
float flush = 1f / 60;
input += flush;
Check(gate.Allow(10, 0, ref flush), "nearby or combat wake bypasses deadline");
output += flush;
Check(Math.Abs(input - output) < .0001, "all skipped sensing delta is carried forward");
Check(allowed >= 19 && allowed <= 21, "far sensor runs about two scans per second");
Check(flush < .55f, "no unbounded elapsed-time debt");
float invalid = float.NaN;
Check(gate.Allow(11, .5f, ref invalid), "invalid native delta fails open");
gate.Reset();
float first = .01f;
gate.Allow(100, .5f, ref first);
float rewind = .01f;
gate.Allow(1, 0, ref rewind);
Check(Math.Abs(rewind - .01f) < .00001, "clock rewind clears previous raid debt");

int[] frameScans = new int[120];
for (ulong id = 1; id <= 64; id++) {
    var sensor = new SensingGate(id * 16);
    for (int frame = 0; frame < frameScans.Length; frame++) {
        float dt = 1f / 60;
        if (sensor.Allow(frame / 60d, .5f, ref dt)) frameScans[frame]++;
    }
}
Check(frameScans.Max() < 16, "distant scans spread across frames instead of one full wave");

foreach (int count in new[] { 16, 40, 80 }) {
    long scans = 0;
    for (int bot = 0; bot < count; bot++) {
        var sensor = new SensingGate((ulong)(bot + 1) * 16);
        float interval = SensingPolicy.Interval(settings, count, bot < 16, false, false, 100, 0, double.NegativeInfinity, 400 * 400);
        for (int frame = 0; frame < 600; frame++) {
            float dt = 1f / 60;
            if (sensor.Allow(frame / 60d, interval, ref dt)) scans++;
        }
    }
    long native = count * 600L;
    Check(count == 16 ? scans == native : scans < native * .5, $"{count} bot load simulation");
    Console.WriteLine($"Synthetic {count} bots / 10s: allowed={scans}, baseline={native}, skipped={native - scans}; not an FPS measurement.");
}
Console.WriteLine($"PASS: {checks} AI sensing policy and scheduling checks.");
