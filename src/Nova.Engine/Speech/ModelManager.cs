using System.Diagnostics;
using System.Security.Cryptography;
using Nova.Core.Intents;

namespace Nova.Engine.Speech;

/// <summary>A downloadable open model, pinned by SHA-256.</summary>
public sealed record ModelPack(
    string Id, string Title, string Url, long Bytes, string Sha256, bool Archive, string Folder, string[] Files)
{
    private const string Releases = "https://github.com/k2-fsa/sherpa-onnx/releases/download/";

    private static readonly string[] TransducerFiles = ["encoder.int8.onnx", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt"];

    public static readonly ModelPack ParakeetEnglish = new(
        "parakeet-v2", "English (Parakeet TDT 0.6B v2)",
        Releases + "asr-models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8.tar.bz2", 482_468_385,
        "6fc4426b54aa549a0019b8a75b8dea59164e71790a37ac56a045ad57f915f714",
        true, "sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8", TransducerFiles);

    public static readonly ModelPack ParakeetMultilingual = new(
        "parakeet-v3", "25 languages (Parakeet TDT 0.6B v3)",
        Releases + "asr-models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2", 487_170_055,
        "1495e91b59d7fc53ddca91f3431758ec99f8fa253fdb0e1e851be0f72b14b0f9",
        true, "sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8", TransducerFiles);

    /// <summary>About a fifth the size, for computers short of memory. English only.</summary>
    public static readonly ModelPack ParakeetSmall = new(
        "parakeet-110m", "English, light (Parakeet TDT 110M)",
        Releases + "asr-models/sherpa-onnx-nemo-parakeet_tdt_transducer_110m-en-36000-int8.tar.bz2", 108_035_095,
        "f628312e9fdf8686374cb01a69425c41732529d540860311f16f37cbc32cfe9b",
        true, "sherpa-onnx-nemo-parakeet_tdt_transducer_110m-en-36000-int8", TransducerFiles);

    /// <summary>
    /// Between the light and standard models in size. Used here for English only. It writes words
    /// that were never said when given noise, so it is only ever given what sounds like speech.
    /// </summary>
    public static readonly ModelPack Canary = new(
        "canary-180m", "English, middle (Canary 180M Flash)",
        Releases + "asr-models/sherpa-onnx-nemo-canary-180m-flash-en-es-de-fr-int8.tar.bz2", 153_692_328,
        "7a38ed8b13f014ad632b09ff8d22e0c6f1359dd046af9235d281dfae841b9ab9",
        true, "sherpa-onnx-nemo-canary-180m-flash-en-es-de-fr-int8", ["encoder.int8.onnx", "decoder.int8.onnx", "tokens.txt"]);

    public static readonly ModelPack Vad = new(
        "vad", "Speech detector (Silero VAD)",
        Releases + "asr-models/silero_vad.onnx", 643_854,
        "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6",
        false, "vad", ["silero_vad.onnx"]);

    public static readonly ModelPack Reasoner = new(
        "reasoner", "Qwen2.5 1.5B",
        "https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/91cad51170dc346986eccefdc2dd33a9da36ead9/qwen2.5-1.5b-instruct-q4_k_m.gguf",
        1_117_320_736, "6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e",
        false, "qwen2.5-1.5b-instruct", ["qwen2.5-1.5b-instruct-q4_k_m.gguf"]);

    // The larger two are packaged by others than their makers: Unsloth, and the llama.cpp project.
    public static readonly ModelPack ReasonerMedium = new(
        "reasoner-qwen35-4b", "Qwen3.5 4B",
        "https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/e87f176479d0855a907a41277aca2f8ee7a09523/Qwen3.5-4B-Q4_K_M.gguf",
        2_740_937_888, "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4",
        false, "qwen3.5-4b", ["Qwen3.5-4B-Q4_K_M.gguf"])
    {
        Chat = ChatFormat.ChatMLWithoutThinking,
        KeepsCopyOfInstructions = true,
    };

    public static readonly ModelPack ReasonerLarge = new(
        "reasoner-gemma4-e4b", "Gemma 4 E4B",
        "https://huggingface.co/ggml-org/gemma-4-E4B-it-GGUF/resolve/8903cb408c7df39cde2ed15fac397e6d7be92951/gemma-4-E4B-it-Q4_0.gguf",
        4_590_807_392, "a555b900214b477d8880e7832e0b8925e139b0159640036b09fe472b6f2097f2",
        false, "gemma-4-e4b", ["gemma-4-E4B-it-Q4_0.gguf"])
    {
        Chat = ChatFormat.Gemma,
        KeepsCopyOfInstructions = true,
    };

    /// <summary>The language models on offer, smallest first.</summary>
    public static IReadOnlyList<ModelPack> Reasoners => [Reasoner, ReasonerMedium, ReasonerLarge];

    public static ModelPack ReasonerById(string? id) => Reasoners.FirstOrDefault(p => p.Id == id) ?? Reasoner;

    /// <summary>The title's first word: "Gemma", "Qwen3.5".</summary>
    public string ShortName => Title.Split(' ')[0];

    /// <summary>For a language model, how it expects its prompts.</summary>
    public ChatFormat Chat { get; init; }

    /// <summary>
    /// A language model whose memory of a request cannot be cut away from its memory of the
    /// instructions, so a copy taken after reading them is put back each time.
    /// </summary>
    public bool KeepsCopyOfInstructions { get; init; }

    /// <summary>The site the file comes from, for telling the user.</summary>
    public string Source => new Uri(Url).Host;

    /// <summary>
    /// The speech models on offer, lightest first, the many-language one last. Only the standard one,
    /// <see cref="ParakeetEnglish"/>, is ever downloaded without being asked for.
    /// </summary>
    public static IReadOnlyList<ModelPack> Recognizers => [ParakeetSmall, Canary, ParakeetEnglish, ParakeetMultilingual];

    /// <summary>
    /// The chosen speech model if it has been downloaded, otherwise the standard one: a choice
    /// never causes a download by itself.
    /// </summary>
    public static ModelPack ChosenRecognizer(string id) =>
        ModelManager.IsInstalled(Recognizer(id)) ? Recognizer(id) : ParakeetEnglish;

    public static ModelPack Recognizer(string id) => id == ParakeetMultilingual.Id ? ParakeetMultilingual
        : id == ParakeetSmall.Id ? ParakeetSmall
        : id == Canary.Id ? Canary
        : ParakeetEnglish;
}

public sealed record DownloadProgress(string Title, long Received, long Total, string Stage);

public static class ModelManager
{
    public static string FolderOf(ModelPack pack) => Path.Combine(AppPaths.Models, pack.Folder);

    public static string FileOf(ModelPack pack, int index = 0) => Path.Combine(FolderOf(pack), pack.Files[index]);

    public static bool IsInstalled(ModelPack pack) => pack.Files.All(f => File.Exists(Path.Combine(FolderOf(pack), f)));

    /// <summary>
    /// Waits until every file of a model can be opened and read right through. The speech library
    /// reads them itself and does not stop to ask: a file that is still held by Windows (for instance
    /// while it checks something just installed) makes it fail with a crash instead of an error.
    /// Reading them also brings them into memory, so loading is then quicker.
    /// </summary>
    public static void WaitUntilReadable(ModelPack pack, int seconds = 60)
    {
        var buffer = new byte[1 << 20];
        var clock = Stopwatch.StartNew();
        var waited = false;
        foreach (var name in pack.Files)
        {
            var path = Path.Combine(FolderOf(pack), name);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                        buffer.Length, FileOptions.SequentialScan);
                    if (file.Length == 0) throw new InvalidDataException($"{name} is empty.");
                    while (file.Read(buffer, 0, buffer.Length) > 0) { }
                    break;
                }
                catch (Exception e) when (e is IOException and not (FileNotFoundException or DirectoryNotFoundException) or UnauthorizedAccessException
                                          && clock.Elapsed.TotalSeconds < seconds)
                {
                    if (!waited) Log.Info($"{pack.Title}: waiting for {name} to be readable ({e.GetType().Name})");
                    waited = true;
                    Thread.Sleep(Math.Min(500, 50 * attempt));
                }
            }
        }

        if (waited) Log.Info($"{pack.Title}: readable after {clock.ElapsedMilliseconds} ms");
    }

    /// <summary>Deletes a model's files, and any part-finished download of it.</summary>
    public static void Uninstall(ModelPack pack)
    {
        // Only ever a folder of its own, directly inside the models folder.
        var folder = Path.GetFullPath(FolderOf(pack));
        var models = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppPaths.Models));
        if (!string.Equals(Path.GetDirectoryName(folder), models, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{pack.Title} is not somewhere it can safely be removed from.");

        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        File.Delete(Path.Combine(AppPaths.Models, pack.Id + ".download"));
    }

    /// <summary>Downloads, verifies and unpacks a model. Safe to call again after a failure.</summary>
    public static async Task InstallAsync(ModelPack pack, IProgress<DownloadProgress>? progress = null, CancellationToken ct = default)
    {
        if (IsInstalled(pack)) return;

        Directory.CreateDirectory(AppPaths.Models);
        var download = Path.Combine(AppPaths.Models, pack.Id + ".download");

        await DownloadAsync(pack, download, progress, ct);

        progress?.Report(new DownloadProgress(pack.Title, pack.Bytes, pack.Bytes, "Checking"));
        await using (var stream = File.OpenRead(download))
        {
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
            if (hash != pack.Sha256)
            {
                stream.Close();
                File.Delete(download);
                throw new InvalidDataException($"The download of {pack.Title} did not match the published file, so it was removed. Try again.");
            }
        }

        if (pack.Archive)
        {
            progress?.Report(new DownloadProgress(pack.Title, pack.Bytes, pack.Bytes, "Unpacking"));
            await UnpackAsync(pack, download, ct);
            File.Delete(download);
        }
        else
        {
            Directory.CreateDirectory(FolderOf(pack));
            File.Move(download, FileOf(pack), overwrite: true);
        }

        if (!IsInstalled(pack)) throw new InvalidDataException($"{pack.Title} did not unpack completely.");
    }

    private static async Task DownloadAsync(ModelPack pack, string path, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("HyperNova/1.0");

        var existing = File.Exists(path) ? new FileInfo(path).Length : 0;
        using var request = new HttpRequestMessage(HttpMethod.Get, pack.Url);
        if (existing > 0) request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(existing, null);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable) return; // already complete
        response.EnsureSuccessStatusCode();

        var resumed = response.StatusCode == System.Net.HttpStatusCode.PartialContent;
        if (!resumed) existing = 0;
        var total = existing + (response.Content.Headers.ContentLength ?? pack.Bytes - existing);

        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var target = new FileStream(path, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write);
        var buffer = new byte[1 << 17];
        var received = existing;
        var lastReport = Stopwatch.StartNew();
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            received += read;
            if (lastReport.ElapsedMilliseconds < 200) continue;
            progress?.Report(new DownloadProgress(pack.Title, received, total, "Downloading"));
            lastReport.Restart();
        }
    }

    private static async Task UnpackAsync(ModelPack pack, string archive, CancellationToken ct)
    {
        var staging = Path.Combine(AppPaths.Models, pack.Id + ".unpack");
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        Directory.CreateDirectory(staging);

        // Windows and macOS both ship bsdtar, which reads .tar.bz2.
        var tar = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "tar.exe") : "/usr/bin/tar";
        var start = new ProcessStartInfo(tar)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true,
            WorkingDirectory = staging,
        };
        start.ArgumentList.Add("-xf");
        start.ArgumentList.Add(archive);

        using var process = Process.Start(start) ?? throw new IOException("Could not start tar.");
        var errors = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        if (process.ExitCode != 0) throw new IOException("Unpacking failed: " + errors.Trim());

        var unpacked = Path.Combine(staging, pack.Folder);
        if (Directory.Exists(FolderOf(pack))) Directory.Delete(FolderOf(pack), recursive: true);
        Directory.Move(unpacked, FolderOf(pack));
        Directory.Delete(staging, recursive: true);
    }
}
