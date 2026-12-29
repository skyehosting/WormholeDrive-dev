using System.Text; using System.Text.RegularExpressions;
using Keen.VRage.Library.Serialization; using Keen.VRage.Library.Serialization.Binary.Archive;

/// What must not be in a world that goes into the public repo: this PC's names and folders, and anybody's Steam ID. The game packs its files, so they are looked at unpacked.
static class PrivateThings {
  public static List<string> In(IEnumerable<string> files) => files.SelectMany(f => Parts(f).SelectMany(p => Found(p.What).Select(w => $"{w} in {Path.GetFileName(f)}{p.Part}"))).Distinct().ToList();

  static IEnumerable<string> Found(byte[] what) {
    // (Text of two bytes a letter may begin at an odd place.)
    string text = Encoding.Latin1.GetString(what) + "\n" + Encoding.Unicode.GetString(what) + "\n" + Encoding.Unicode.GetString(what, Math.Min(1, what.Length), Math.Max(0, what.Length - 1));
    foreach (string name in new[] { Environment.UserName, Environment.MachineName }) if (text.Contains(name, StringComparison.OrdinalIgnoreCase)) yield return "a name of this PC";
    if (Regex.IsMatch(text, @"[\\/]Users[\\/]|[A-Z]:[\\/]", RegexOptions.IgnoreCase)) yield return "a folder of this PC";
    if (Regex.IsMatch(text, "7656119[0-9]{10}")) yield return "a Steam ID";
    for (int i = 4; i + 4 <= what.Length; i++) if (what[i] == 1 && what[i + 1] == 0 && what[i + 2] == 0x10 && what[i + 3] == 1) { yield return "a Steam ID (as a number)"; break; }
  }

  static List<(string Part, byte[] What)> Parts(string file) {
    // (By how it begins: a blueprint's files are packed too, and have other names.)
    if (!File.ReadAllBytes(file).AsSpan().StartsWith("VR3B"u8)) return [("", File.ReadAllBytes(file))];
    using var stream = File.OpenRead(file); var parser = new BinaryArchiveParser(new SerializationContext(stream)); var header = parser.ReadHeader(); var parts = new List<(string, byte[])>();
    var chunks = new Dictionary<string, ChunkArchiveEntry> { ["main"] = header.MainChunk, ["types"] = new(header.TypeTable, default, false), ["bundles"] = new(header.BundleTable, default, false) }; if (header.ChunkCount > 0) parser.ReadChunkTable(in header, chunks);
    foreach (var (name, chunk) in chunks) { var what = new byte[chunk.UncompressedSize]; var entry = chunk; parser.ReadChunk(in entry, what, name); parts.Add(($" ({name})", what)); }
    return parts;
  }
}
