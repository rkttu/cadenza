using System.Text;
using System.Text.Json.Serialization;

namespace Cadenza.UnitTests;

public sealed class CoreTests
{
    [Fact]
    public void FilesRoundTripUtf8WithoutBom()
    {
        using var directory = Fs.TempDir();
        var file = Path.Combine(directory.Path, "text.txt");
        const string content = "한글 UTF-8";
        Fs.WriteText(file, content);
        Assert.Equal(Encoding.UTF8.GetBytes(content), Fs.ReadBytes(file));
        Assert.Equal(content, Fs.ReadText(file));
    }

    [Fact]
    public void JsonRoundTripsWithSourceGeneratedContext()
    {
        var value = new UnitMessage("candidate");
        var json = Json.Stringify(value, UnitJsonContext.Default);
        Assert.Equal(value, Json.Parse<UnitMessage>(json, UnitJsonContext.Default));
    }
}

internal sealed record UnitMessage(string Value);

[JsonSerializable(typeof(UnitMessage))]
internal partial class UnitJsonContext : JsonSerializerContext;
