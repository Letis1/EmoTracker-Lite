using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace EmoTracker.Data.Packages
{
    public class ZipPackageSource : IGamePackageSource
    {
        private ZipArchive mArchive;
        private readonly object mArchiveLock = new object();
        private string mPath;

        public string ArchivePath
        {
            get { return mPath; }
        }

        public IEnumerable<string> Files
        {
            get
            {
                List<string> files = new List<string>();

                if (mArchive != null)
                {
                    lock (mArchiveLock)
                    {
                        foreach (ZipArchiveEntry entry in mArchive.Entries)
                        {
                            if (!string.IsNullOrWhiteSpace(entry.FullName) && !entry.FullName.EndsWith("/"))
                                files.Add(entry.FullName);
                        }
                    }

                    files.Sort(FileListSort);
                }

                return files;
            }
        }

        public string PackPath { get { return mPath; } }

        private int FileListSort(string x, string y)
        {
            

            if (Path.GetDirectoryName(x) == null && Path.GetDirectoryName(y) != null)
                return 1;
            else if (Path.GetDirectoryName(x) != null && Path.GetDirectoryName(y) == null)
                return -1;

            return x.CompareTo(y);
        }

        public ZipPackageSource(string path)
        {
            mPath = path;
            AcquireStorage();
        }

       

        public Stream Open(string path)
        {
            if (mArchive != null && !string.IsNullOrWhiteSpace(path))
            {
                // ZipArchive is NOT thread-safe for concurrent reads.  The async
                // image pre-cache worker resolves images on a background thread
                // while the UI thread may also open streams (e.g. PopulateDimensions
                // during pack load).  Serialize all access to prevent corruption.
                lock (mArchiveLock)
                {
                    ZipArchiveEntry entry = mArchive.GetEntry(path);
                    if (entry != null)
                    {
                        using (Stream src = entry.Open())
                        {
                            MemoryStream stream = new MemoryStream();
                            src.CopyTo(stream);
                            stream.Seek(0, SeekOrigin.Begin);
                            return stream;
                        }
                    }
                }
            }

            return null;
        }

        public bool Exists(string path)
        {
            if (mArchive == null || string.IsNullOrWhiteSpace(path))
                return false;

            lock (mArchiveLock)
            {
                return mArchive.GetEntry(path) != null;
            }
        }

        public Stream OpenPrefix(string path, int maxBytes)
        {
            if (mArchive == null || string.IsNullOrWhiteSpace(path) || maxBytes <= 0)
                return null;

            lock (mArchiveLock)
            {
                ZipArchiveEntry entry = mArchive.GetEntry(path);
                if (entry == null)
                    return null;

                MemoryStream stream = new MemoryStream(maxBytes);
                using (Stream src = entry.Open())
                {
                    byte[] chunk = new byte[4096];
                    int remaining = maxBytes;
                    while (remaining > 0)
                    {
                        int read = src.Read(chunk, 0, remaining < chunk.Length ? remaining : chunk.Length);
                        if (read <= 0)
                            break;
                        stream.Write(chunk, 0, read);
                        remaining -= read;
                    }
                }
                stream.Seek(0, SeekOrigin.Begin);
                return stream;
            }
        }

        public void AcquireStorage()
        {
            ReleaseStorage();

            try
            {
                using (Stream src = File.OpenRead(mPath))
                {
                    MemoryStream stream = new MemoryStream();
                    src.CopyTo(stream);
                    stream.Seek(0, SeekOrigin.Begin);

                    mArchive = new ZipArchive(stream, ZipArchiveMode.Read, false);

                    src.Close();
                }
            }
            catch
            {
            }
        }

        public void ReleaseStorage()
        {
            if (mArchive != null)
            {
                mArchive.Dispose();
                mArchive = null;
            }
        }
    }
}
