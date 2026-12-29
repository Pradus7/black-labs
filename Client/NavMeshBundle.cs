using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Pradus.BlackLabs;

/// <summary>
/// Copies the normal Lab's walkable areas out of the player's own game files into a bundle the game can load,
/// so that the mod doesn't have to ship any game data. Reads the game's files, never changes them.
/// </summary>
public static class NavMeshBundle
{
    private const string Engine = "6000.5.7f1", Scene = "Assets/Content/Locations/Laboratory/Laboratory_AI.unity";
    private const string Name = "blacklabs/laboratory_navmesh.bundle", InnerName = "CAB-b1ac71ab500000000000000000000001";
    private const int BuildSettings = 141, AssetBundle = 142, NavMeshData = 238;
    // The engine's ID for how it stores an AssetBundle. Belongs to this engine version only, hence the check in Find.
    private static readonly byte[] AssetBundleLayout = Convert.FromHexString("97da5f4688e45a57c8b42d4f42497297");

    public static void Make(string gameData, string target)
    {
        var settings = Find(File.ReadAllBytes(Path.Combine(gameData, "globalgamemanagers")), BuildSettings).Data;
        var scenes = Regex.Matches(Encoding.Latin1.GetString(settings), @"Assets/[\x20-\x7e]+?\.unity");
        var index = -1;
        for (var i = 0; i < scenes.Count; i++)
            if (scenes[i].Value == Scene) index = i;
        if (index < 0) throw new InvalidDataException("the game has no normal Lab");
        var (areas, layout) = Find(File.ReadAllBytes(Path.Combine(gameData, $"sharedassets{index}.assets")), NavMeshData);
        File.WriteAllBytes(target, Bundle(Asset(areas, layout)));
    }

    /// <summary>Finds the first object of a type in one of the game's asset files (format 22 or 23, without type descriptions).</summary>
    private static (byte[] Data, byte[] Layout) Find(byte[] file, int type)
    {
        var format = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(8));
        var dataStart = BinaryPrimitives.ReadInt64BigEndian(file.AsSpan(32));
        using var r = new BinaryReader(new MemoryStream(file));
        r.BaseStream.Position = 48;
        var engine = new StringBuilder();
        for (var c = r.ReadByte(); c != 0; c = r.ReadByte()) engine.Append((char)c);
        if (format is not (22 or 23) || engine.ToString() != Engine) throw new InvalidDataException($"made for engine {Engine}, the game has {engine}");
        r.ReadInt32(); // platform
        if (r.ReadBoolean()) throw new InvalidDataException("unexpected type descriptions");

        var types = new (int Id, byte[] Layout)[r.ReadInt32()];
        for (var i = 0; i < types.Length; i++)
        {
            var id = r.ReadInt32();
            r.ReadBytes(3); // stripped, script index
            if (id == 114) r.ReadBytes(16); // script ID
            types[i] = (id, r.ReadBytes(16));
        }

        var count = r.ReadInt32();
        for (var i = 0; i < count; i++)
        {
            r.BaseStream.Position = (r.BaseStream.Position + 3) & ~3;
            r.ReadInt64(); // object ID
            var start = dataStart + r.ReadInt64();
            var size = r.ReadUInt32();
            var found = types[r.ReadInt32()];
            if (found.Id == type) return (file.AsSpan((int)start, (int)size).ToArray(), found.Layout);
        }
        throw new InvalidDataException($"no object of type {type}");
    }

    private static byte[] Asset(byte[] areas, byte[] areasLayout)
    {
        // Object 1 lists the contents, object 2 is the areas.
        var list = Write(w =>
        {
            Text(w, Name);
            w.Write(1); Reference(w, 2);                                                       // to load
            w.Write(1); Text(w, "laboratory_navmesh"); w.Write(0); w.Write(1); Reference(w, 2); // by name
            w.Write(0); w.Write(0); Reference(w, 0);                                           // no main asset
            w.Write(1);                                                                        // compatibility version
            Text(w, Name);
            w.Write(0);                                                                        // needs no other bundles
            w.Write(0);                                                                        // not a scene
            w.Write(1); w.Write(0); w.Write(0);                                                // explicit layout, path flags, scenes
        });
        var areasAt = (list.Length + 15) & ~15;

        var meta = Write(w =>
        {
            Zero(w, Engine);
            w.Write(19);    // Windows
            w.Write(false); // no type descriptions
            w.Write(2);
            Type(w, AssetBundle, AssetBundleLayout);
            Type(w, NavMeshData, areasLayout);
            w.Write(2);
            Object(w, 1, 0, list.Length, 0);
            Object(w, 2, areasAt, areas.Length, 1);
            w.Write(0); w.Write(0); w.Write(0); // scripts, other files, referenced types
            w.Write((byte)0);
        }, 48);
        var dataAt = (48 + meta.Length + 15) & ~15;

        return Write(w =>
        {
            w.Write(0L); Big(w, 23); Big(w, 0); w.Write(0);
            Big(w, meta.Length); Big(w, (long)dataAt + areasAt + areas.Length); Big(w, (long)dataAt); w.Write(0L);
            w.Write(meta); Pad(w, 16);
            w.Write(list); Pad(w, 16);
            w.Write(areas);
        });
    }

    private static byte[] Bundle(byte[] asset)
    {
        var info = Write(w =>
        {
            w.Write(new byte[16]);
            Big(w, 1); Big(w, asset.Length); Big(w, asset.Length); w.Write((byte)0); w.Write((byte)0x40);
            Big(w, 1); Big(w, 0L); Big(w, (long)asset.Length); Big(w, 4); Zero(w, InnerName);
        });
        var bundle = Write(w =>
        {
            Zero(w, "UnityFS"); Big(w, 8); Zero(w, "5.x.x"); Zero(w, Engine);
            w.Write(0L); // full size, filled in below
            Big(w, info.Length); Big(w, info.Length); Big(w, 0x240); Pad(w, 16);
            w.Write(info); Pad(w, 16);
            w.Write(asset);
        });
        BinaryPrimitives.WriteInt64BigEndian(bundle.AsSpan(8 + 4 + 6 + Engine.Length + 1), bundle.Length);
        return bundle;
    }

    private static byte[] Write(Action<BinaryWriter> write, int offset = 0)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write(new byte[offset]); // alignment counts from the start of the file
        write(w);
        w.Flush();
        return s.ToArray()[offset..];
    }

    private static void Pad(BinaryWriter w, int to) { while (w.BaseStream.Position % to != 0) w.Write((byte)0); }
    private static void Zero(BinaryWriter w, string s) { w.Write(Encoding.ASCII.GetBytes(s)); w.Write((byte)0); }
    private static void Text(BinaryWriter w, string s) { w.Write(s.Length); w.Write(Encoding.ASCII.GetBytes(s)); Pad(w, 4); }
    private static void Reference(BinaryWriter w, long id) { w.Write(0); w.Write(id); }
    private static void Type(BinaryWriter w, int id, byte[] layout) { w.Write(id); w.Write(false); w.Write((short)-1); w.Write(layout); }
    private static void Object(BinaryWriter w, long id, long at, int size, int type) { Pad(w, 4); w.Write(id); w.Write(at); w.Write(size); w.Write(type); }
    private static void Big(BinaryWriter w, int v) => w.Write(BinaryPrimitives.ReverseEndianness(v));
    private static void Big(BinaryWriter w, long v) => w.Write(BinaryPrimitives.ReverseEndianness(v));
}
