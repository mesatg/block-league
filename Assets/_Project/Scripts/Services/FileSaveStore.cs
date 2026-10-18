using System.IO;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>One file per slot. Writes go to a temp file first and then replace the target, so a crash
    /// mid-write leaves the previous file intact.</summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _directory;

        public FileSaveStore(string directory)
        {
            _directory = directory;
        }

        public byte[] Read(string slot)
        {
            string path = PathFor(slot);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        public void Write(string slot, byte[] data)
        {
            Directory.CreateDirectory(_directory);
            string path = PathFor(slot);
            string temp = path + ".tmp";

            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private string PathFor(string slot) => Path.Combine(_directory, slot + ".dat");
    }
}
