using System.Text;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Configures a <see cref="Program"/> instance.
/// </summary>
public delegate void ProgramOption(Program program);

/// <summary>
/// Option factory methods matching Bubble Tea v2's <c>With*</c> / <c>Without*</c> API.
/// </summary>
public static class ProgramOptions
{
    public static ProgramOption WithContext(CancellationToken cancellationToken) =>
        p => p.ExternalCancellationToken = cancellationToken;

    public static ProgramOption WithOutput(TextWriter output) =>
        p => p.CustomOutputStream = new TextWriterStream(output);

    public static ProgramOption WithOutput(Stream output) =>
        p => p.CustomOutputStream = output;

    public static ProgramOption WithInput(Stream? input) =>
        p =>
        {
            p.CustomInputStream = input;
            p.DisableInput = input is null;
        };

    public static ProgramOption WithEnvironment(IReadOnlyDictionary<string, string> env) =>
        p => p.CustomEnv = env;

    public static ProgramOption WithEnvironment(IEnumerable<string> envPairs) =>
        p =>
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in envPairs)
            {
                int eq = entry.IndexOf('=');
                if (eq > 0)
                    dict[entry[..eq]] = entry[(eq + 1)..];
            }
            p.CustomEnv = dict;
        };

    public static ProgramOption WithoutSignalHandler() =>
        p => p.DisableSignalHandler = true;

    public static ProgramOption WithoutSignals() =>
        p => p.IgnoreSignals = true;

    public static ProgramOption WithoutCatchPanics() =>
        p => p.DisableCatchPanics = true;

    public static ProgramOption WithoutRenderer() =>
        p => p.DisableRenderer = true;

    public static ProgramOption WithFilter(Func<IModel, IMsg, IMsg?> filter) =>
        p => p.Filter = filter;

    public static ProgramOption WithFPS(int fps) =>
        p => p.Fps = fps;

    public static ProgramOption WithColorProfile(ColorProfile profile) =>
        p => p.ForcedColorProfile = profile;

    public static ProgramOption WithWindowSize(int width, int height) =>
        p =>
        {
            p.InitialWidth = width;
            p.InitialHeight = height;
        };
}

internal sealed class TextWriterStream(TextWriter writer) : Stream
{
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty) return;
        writer.Write(Encoding.UTF8.GetString(buffer));
    }

    public override void Flush() => writer.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
