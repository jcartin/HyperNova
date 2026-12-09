using System.Runtime.InteropServices;
using Nova.Engine.Speech;
using static Nova.Mac.ObjC;

namespace Nova.Mac;

/// <summary>
/// The default microphone through AudioToolbox, at 16 kHz mono so the speech model can take it as is.
/// Open only between <see cref="Start"/> and <see cref="Stop"/>; the audio stays in memory.
/// </summary>
internal static unsafe class Microphone
{
    private const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    private const int Rate = SpeechRecognizer.SampleRate, BufferBytes = Rate / 20 * sizeof(float); // 50 ms each

    private static readonly Lock Gate = new();
    private static List<float>? _heard;
    private static nint _queue;

    /// <summary>
    /// Has macOS ask about the microphone now, on first launch, rather than in the middle of the first
    /// dictation. Returns what is wrong, said for a person, or null when the microphone is allowed.
    /// </summary>
    public static string? Prepare()
    {
        var av = NativeLibrary.Load("/System/Library/Frameworks/AVFoundation.framework/AVFoundation");
        var audio = Marshal.ReadIntPtr(NativeLibrary.GetExport(av, "AVMediaTypeAudio"));
        switch (Send(Class("AVCaptureDevice"), Sel("authorizationStatusForMediaType:"), audio))
        {
            case 0: // not asked yet: opening the microphone is what asks
                Start();
                Stop();
                return null;
            case 3: // allowed
                return null;
            default: // turned off, or not allowed on this Mac
                Settings.Open("Privacy_Microphone");
                return "Nova needs the microphone: switch Nova on under System Settings → Privacy & Security → Microphone.";
        }
    }

    public static void Start()
    {
        lock (Gate) _heard = [];
        var format = new Format
        {
            SampleRate = Rate, FormatId = 0x6C70636D /* 'lpcm' */, Flags = 1 | 8 /* float, packed */,
            BytesPerPacket = 4, FramesPerPacket = 1, BytesPerFrame = 4, Channels = 1, Bits = 32,
        };
        nint queue;
        Check(AudioQueueNewInput(&format, &OnAudio, 0, 0, 0, 0, &queue));
        _queue = queue;
        for (var i = 0; i < 3; i++)
        {
            Buffer* buffer;
            Check(AudioQueueAllocateBuffer(queue, BufferBytes, &buffer));
            Check(AudioQueueEnqueueBuffer(queue, buffer, 0, 0));
        }

        Check(AudioQueueStart(queue, 0));
    }

    /// <summary>Closes the microphone and hands over everything heard since <see cref="Start"/>.</summary>
    public static float[] Stop()
    {
        if (_queue != 0)
        {
            Thread.Sleep(150); // the last word is often still being said as the key comes up
            AudioQueueStop(_queue, 1);
            AudioQueueDispose(_queue, 1);
            _queue = 0;
        }

        lock (Gate)
        {
            var heard = _heard?.ToArray() ?? [];
            _heard = null;
            return heard;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAudio(nint user, nint queue, Buffer* buffer, nint startTime, uint packets, nint descriptions)
    {
        lock (Gate)
        {
            if (_heard is null) return; // stopping
            _heard.AddRange(new ReadOnlySpan<float>((void*)buffer->Data, (int)buffer->Size / sizeof(float)));
        }

        AudioQueueEnqueueBuffer(queue, buffer, 0, 0);
    }

    private static void Check(int status)
    {
        if (status != 0) throw new IOException($"The microphone could not be opened (AudioToolbox error {status}).");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Format
    {
        public double SampleRate;
        public uint FormatId, Flags, BytesPerPacket, FramesPerPacket, BytesPerFrame, Channels, Bits, Reserved;
    }

    // Only the leading fields of AudioQueueBuffer that are read.
    [StructLayout(LayoutKind.Sequential)]
    private struct Buffer
    {
        public uint Capacity;
        public nint Data;
        public uint Size;
    }

    [DllImport(AudioToolbox)]
    private static extern int AudioQueueNewInput(Format* format,
        delegate* unmanaged<nint, nint, Buffer*, nint, uint, nint, void> callback,
        nint userData, nint runLoop, nint runLoopMode, uint flags, nint* queue);

    [DllImport(AudioToolbox)] private static extern int AudioQueueAllocateBuffer(nint queue, uint bytes, Buffer** buffer);
    [DllImport(AudioToolbox)] private static extern int AudioQueueEnqueueBuffer(nint queue, Buffer* buffer, uint packets, nint descriptions);
    [DllImport(AudioToolbox)] private static extern int AudioQueueStart(nint queue, nint startTime);
    [DllImport(AudioToolbox)] private static extern int AudioQueueStop(nint queue, byte immediate);
    [DllImport(AudioToolbox)] private static extern int AudioQueueDispose(nint queue, byte immediate);
}
