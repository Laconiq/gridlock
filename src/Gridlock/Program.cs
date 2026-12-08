using Gridlock.Core;
using Raylib_cs;

bool benchmark = args.Contains("--benchmark");
bool profile = args.Contains("--profile");
bool screenshot = args.Contains("--screenshot");
int benchFrames = 0;
double benchSeconds = 30;

for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--frames")
        int.TryParse(args[i + 1], out benchFrames);
    if (args[i] == "--seconds")
        double.TryParse(args[i + 1], out benchSeconds);
}

// Resources are copied next to the executable; outputs stay in the directory the game was launched from.
string launchDir = Directory.GetCurrentDirectory();
Directory.SetCurrentDirectory(AppContext.BaseDirectory);

var flags = ConfigFlags.ResizableWindow;
if (!benchmark)
    flags |= ConfigFlags.VSyncHint;

Raylib.SetConfigFlags(flags);
Raylib.InitWindow(1920, 1080, "Gridlock");
// Escape is a gameplay key (close panel, restart), not a quit shortcut.
Raylib.SetExitKey(KeyboardKey.Null);
Raylib.InitAudioDevice();

var profiler = Profiler.Instance;
if (benchmark || profile)
{
    profiler.Enabled = true;
    profiler.EnableCsvLog(Path.Combine(launchDir, "profile.csv"));
}

var game = new GameLoop();
game.Initialize();

game.BenchmarkMode = benchmark || screenshot;
int screenshotFrame = benchFrames > 0 ? benchFrames : 120;
if (benchmark || screenshot)
    game.StartBenchmark();

int frame = 0;
var benchSw = System.Diagnostics.Stopwatch.StartNew();
while (!Raylib.WindowShouldClose())
{
    if (screenshot && frame == screenshotFrame)
        game.RequestScreenshot(Path.Combine(launchDir, "screenshot.png"));

    game.RunFrame();
    frame++;

    if (benchmark)
    {
        if (!screenshot && benchFrames > 0 && frame >= benchFrames) break;
        if (benchFrames == 0 && benchSw.Elapsed.TotalSeconds >= benchSeconds) break;
    }
    if (screenshot && frame >= screenshotFrame + 10)
        break;
}

if (profiler.Enabled)
{
    var report = profiler.GenerateReport();
    Console.WriteLine(report);
    File.WriteAllText(Path.Combine(launchDir, "profile_report.txt"), report);
    profiler.Shutdown();
}

game.Shutdown();
Raylib.CloseAudioDevice();
Raylib.CloseWindow();
