// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.ReferenceImages;

// Every message here does its own bounds checks while reading. Nothing coming from the other side
// is trusted: lengths are checked before allocating, and slots/hashes are validated again by the
// handlers.

internal static class ReferenceImageWire
{
    public static byte[] ReadImage(NetIncomingMessage buffer)
    {
        var length = buffer.ReadVariableInt32();
        if (length < 0 || length > CharacterReferenceImages.MaxWireBytes)
            throw new InvalidDataException($"Reference image payload of {length} bytes is out of range.");

        buffer.AssertAtLeastSize(length);
        return buffer.ReadBytes(length);
    }

    public static void WriteImage(NetOutgoingMessage buffer, byte[] data)
    {
        buffer.WriteVariableInt32(data.Length);
        buffer.Write(data);
    }

    public static string ReadHash(NetIncomingMessage buffer)
    {
        var hash = buffer.ReadString();
        // An empty string means "no image"; anything else must look like a hash.
        if (hash.Length != 0 && !CharacterReferenceImages.IsValidHash(hash))
            throw new InvalidDataException("Malformed reference image hash.");

        return hash;
    }
}

/// <summary>
///     Client -> server: store this image in a slot of one of my saved characters.
/// </summary>
public sealed class MsgReferenceImageUpload : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public int CharacterSlot;
    public byte ImageIndex;
    public byte[] Data = Array.Empty<byte>();

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        CharacterSlot = buffer.ReadInt32();
        ImageIndex = buffer.ReadByte();
        Data = ReferenceImageWire.ReadImage(buffer);
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(CharacterSlot);
        buffer.Write(ImageIndex);
        ReferenceImageWire.WriteImage(buffer, Data);
    }
}

/// <summary>
///     Client -> server: remove the image in a slot of one of my characters.
/// </summary>
public sealed class MsgReferenceImageDelete : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public int CharacterSlot;
    public byte ImageIndex;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        CharacterSlot = buffer.ReadInt32();
        ImageIndex = buffer.ReadByte();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(CharacterSlot);
        buffer.Write(ImageIndex);
    }
}

/// <summary>
///     Client -> server: which images does this character of mine have?
/// </summary>
public sealed class MsgReferenceImageSlotRequest : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public int CharacterSlot;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        CharacterSlot = buffer.ReadInt32();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(CharacterSlot);
    }
}

/// <summary>
///     Server -> client: the images a character has, and the outcome of the last upload/delete if this
///     is a reply to one.
/// </summary>
public sealed class MsgReferenceImageSlotState : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public int CharacterSlot;

    /// <summary>
    ///     One hash per image slot, empty when the slot has no image.
    /// </summary>
    public string[] Hashes = new string[CharacterReferenceImages.SlotCount];

    /// <summary>
    ///     Image slot the result below refers to, or -1 when this is just a state refresh.
    /// </summary>
    public int ResultIndex = -1;

    public ReferenceImageError Error;

    /// <summary>
    ///     How many images the player has stored across all of their characters.
    /// </summary>
    public int UsedCount;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        CharacterSlot = buffer.ReadInt32();
        Hashes = new string[CharacterReferenceImages.SlotCount];
        for (var i = 0; i < CharacterReferenceImages.SlotCount; i++)
        {
            Hashes[i] = ReferenceImageWire.ReadHash(buffer);
        }

        ResultIndex = buffer.ReadInt32();
        Error = (ReferenceImageError) buffer.ReadByte();
        UsedCount = buffer.ReadInt32();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(CharacterSlot);
        for (var i = 0; i < CharacterReferenceImages.SlotCount; i++)
        {
            buffer.Write(i < Hashes.Length ? Hashes[i] ?? string.Empty : string.Empty);
        }

        buffer.Write(ResultIndex);
        buffer.Write((byte) Error);
        buffer.Write(UsedCount);
    }
}

/// <summary>
///     Client -> server: send me the image with this hash.
/// </summary>
public sealed class MsgReferenceImageRequest : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public string Hash = string.Empty;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Hash = ReferenceImageWire.ReadHash(buffer);
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Hash);
    }
}

/// <summary>
///     Server -> client: the requested image. Empty data means it isn't available to you.
/// </summary>
public sealed class MsgReferenceImageData : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public string Hash = string.Empty;
    public byte[] Data = Array.Empty<byte>();

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Hash = ReferenceImageWire.ReadHash(buffer);
        Data = ReferenceImageWire.ReadImage(buffer);
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Hash);
        ReferenceImageWire.WriteImage(buffer, Data);
    }
}
