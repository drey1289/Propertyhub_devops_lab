using System.Buffers.Binary;
using PropertyHub.Contracts;

namespace PropertyHub.Api.Data;

public static class Mp4Video
{
    public static bool IsValid(byte[] data)
    {
        if (data.Length > ListingMediaLimits.VideoBytes)
            return false;

        ReadOnlySpan<byte> boxes = data;
        if (!ReadBox(ref boxes, out var type, out var contents) || !type.SequenceEqual("ftyp"u8)
            || !HasMp4Brand(contents))
            return false;

        var hasVideoTrack = false;
        var hasMedia = false;
        while (!boxes.IsEmpty)
        {
            if (!ReadBox(ref boxes, out type, out contents))
                return false;

            if (type.SequenceEqual("moov"u8))
                hasVideoTrack |= HasVideoTrack(contents);
            if (type.SequenceEqual("mdat"u8))
                hasMedia |= !contents.IsEmpty;
        }
        return hasVideoTrack && hasMedia;
    }

    private static bool HasMp4Brand(ReadOnlySpan<byte> contents)
    {
        if (contents.Length < 8 || contents.Length % 4 != 0)
            return false;

        // The second word is the version. Other words identify the format and compatible brands.
        for (var offset = 0; offset < contents.Length; offset += 4)
        {
            if (offset == 4)
                continue;

            var brand = contents.Slice(offset, 4);
            if (brand.SequenceEqual("isom"u8) || brand.StartsWith("iso"u8)
                || brand.StartsWith("mp4"u8) || brand.SequenceEqual("avc1"u8)
                || brand.SequenceEqual("M4V "u8) || brand.SequenceEqual("MSNV"u8))
                return true;
        }
        return false;
    }

    private static bool HasVideoTrack(ReadOnlySpan<byte> movie)
    {
        while (ReadBox(ref movie, out var trackType, out var track))
        {
            if (!trackType.SequenceEqual("trak"u8))
                continue;

            while (ReadBox(ref track, out var mediaType, out var media))
            {
                if (!mediaType.SequenceEqual("mdia"u8))
                    continue;

                while (ReadBox(ref media, out var handlerType, out var handler))
                {
                    if (handlerType.SequenceEqual("hdlr"u8) && handler.Length >= 12
                        && handler.Slice(8, 4).SequenceEqual("vide"u8))
                        return true;
                }
            }
        }
        return false;
    }

    private static bool ReadBox(ref ReadOnlySpan<byte> boxes, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> contents)
    {
        type = default;
        contents = default;
        if (boxes.Length < 8)
            return false;

        ulong length = BinaryPrimitives.ReadUInt32BigEndian(boxes);
        var header = 8;
        if (length == 1 && boxes.Length >= 16)
        {
            length = BinaryPrimitives.ReadUInt64BigEndian(boxes[8..]);
            header = 16;
        }
        else if (length == 0)
        {
            length = (ulong)boxes.Length;
        }

        if (length < (ulong)header || length > (ulong)boxes.Length)
            return false;

        type = boxes.Slice(4, 4);
        contents = boxes[header..(int)length];
        boxes = boxes[(int)length..];
        return true;
    }
}
