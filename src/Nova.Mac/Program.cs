using System.Collections.Concurrent;
using System.Diagnostics;
using Nova.Core.Text;
using Nova.Engine.Speech;
using Nova.Mac;

// One Nova at a time: two would both hear the key and both type.
if (Process.GetProcessesByName("nova-mac").Any(p => p.Id != Environment.ProcessId))
{
    Console.WriteLine("Nova is already running.");
    return;
}

// nova-mac [--model parakeet-v2|parakeet-v3|parakeet-110m|canary-180m] [--file speech.wav]
var options = args.Chunk(2).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1]);
var pack = ModelPack.Recognizer(options.GetValueOrDefault("--model", ModelPack.ParakeetEnglish.Id));
ModelPack[] needed = pack == ModelPack.Canary ? [ModelPack.Vad, pack] : [pack];
foreach (var p in needed.Where(p => !ModelManager.IsInstalled(p)))
{
    Console.WriteLine($"Downloading {p.Title} from {p.Source} ({p.Bytes / 1_000_000} MB, once)…");
    // Waited on, not awaited, so the rest stays on the main thread, where AppKit has to run.
    ModelManager.InstallAsync(p, new Progress<DownloadProgress>(d =>
        Console.Write($"\r  {d.Stage} {d.Received * 100 / Math.Max(1, d.Total)}%   "))).GetAwaiter().GetResult();
    Console.WriteLine();
}

Console.WriteLine($"Loading {pack.Title}…");
using var recognizer = new SpeechRecognizer(pack);

// A check without microphone or keyboard: print what a 16-bit WAV file says.
if (options.TryGetValue("--file", out var wav))
{
    Console.WriteLine(CleanupPipeline.Clean(recognizer.Transcribe(Nova.Cli.Wav.Read(wav)), new CleanupOptions()));
    return;
}

// Everything slow happens here, one thing at a time, so the key listener never waits.
var work = new BlockingCollection<Action>();
new Thread(() =>
{
    foreach (var job in work.GetConsumingEnumerable())
    {
        try { job(); }
        catch (Exception e)
        {
            Console.WriteLine("  " + e.Message);
            MenuBar.Show(MenuBar.State.Problem, e.Message);
        }
    }
}) { IsBackground = true }.Start();

var micProblem = Microphone.Prepare();
if (micProblem is not null) Console.WriteLine(micProblem);
Console.WriteLine("Ready. Hold Right Option, talk, let go. Stop from the menu bar icon.");
Keyboard.Listen(
    down: () => work.Add(() =>
    {
        Microphone.Start();
        MenuBar.Show(MenuBar.State.Listening);
        Chime("Tink");
        Console.WriteLine("  Listening…");
    }),
    up: () => work.Add(() =>
    {
        var audio = Microphone.Stop();
        MenuBar.Show(MenuBar.State.Working);
        if (audio.Length > 0 && audio.Max(Math.Abs) < 1e-4f)
        {
            const string silent = "No sound from the microphone. Switch Nova on under System Settings → " +
                                  "Privacy & Security → Microphone.";
            Console.WriteLine("  " + silent);
            MenuBar.Show(MenuBar.State.Problem, silent);
            return;
        }

        var clock = Stopwatch.StartNew();
        var text = CleanupPipeline.Clean(recognizer.Transcribe(audio), new CleanupOptions());
        if (text.Length == 0)
        {
            Console.WriteLine("  Didn't catch that.");
            MenuBar.Show(MenuBar.State.Idle);
            return;
        }

        Keyboard.Type(text);
        MenuBar.Show(MenuBar.State.Idle);
        Console.WriteLine($"  {audio.Length / (double)SpeechRecognizer.SampleRate:0.0}s → {clock.ElapsedMilliseconds} ms: {text}");
    }),
    cancel: () => work.Add(() =>
    {
        Microphone.Stop();
        MenuBar.Show(MenuBar.State.Idle);
    }),
    ready: () => MenuBar.Show(micProblem is null ? MenuBar.State.Idle : MenuBar.State.Problem, micProblem));
MenuBar.Run(Keyboard.Missing ?? micProblem);

static void Chime(string name) =>
    Process.Start("/usr/bin/afplay", $"/System/Library/Sounds/{name}.aiff")?.Dispose();
