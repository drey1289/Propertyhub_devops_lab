using System.Buffers.Binary;
using PropertyHub.Api.Data;
using PropertyHub.Contracts;

namespace PropertyHub.Tests;

public sealed class VideoTests
{
    [Fact]
    public void AcceptsAnMp4ContainerWithVideoMedia()
    {
        Assert.True(Mp4Video.IsValid(Container("vide"u8)));
    }

    [Fact]
    public void RejectsAudioAndFilesWithoutMedia()
    {
        Assert.False(Mp4Video.IsValid(Container("soun"u8)));
        Assert.False(Mp4Video.IsValid(Box("ftyp"u8, "isom\0\0\0\0"u8)));
    }

    [Fact]
    public void RejectsTruncatedBoxesAndFilesOverTheUploadLimit()
    {
        var video = Container("vide"u8);

        Assert.False(Mp4Video.IsValid(video[..^1]));
        Assert.False(Mp4Video.IsValid(new byte[ListingMediaLimits.VideoBytes + 1]));
    }

    private static byte[] Container(ReadOnlySpan<byte> handler)
    {
        var handlerData = new byte[12];
        handler.CopyTo(handlerData.AsSpan(8));

        var header = Box("ftyp"u8, "isom\0\0\0\0"u8);
        var movie = Box("moov"u8, Box("trak"u8, Box("mdia"u8, Box("hdlr"u8, handlerData))));
        var media = Box("mdat"u8, [0, 1, 2]);
        return [.. header, .. movie, .. media];
    }

    private static byte[] Box(ReadOnlySpan<byte> type, ReadOnlySpan<byte> contents)
    {
        var data = new byte[8 + contents.Length];
        BinaryPrimitives.WriteInt32BigEndian(data, data.Length);
        type.CopyTo(data.AsSpan(4));
        contents.CopyTo(data.AsSpan(8));
        return data;
    }
}
