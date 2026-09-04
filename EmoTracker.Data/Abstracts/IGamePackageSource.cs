using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmoTracker.Data
{
    public interface IGamePackageSource
    {
        void AcquireStorage();
        void ReleaseStorage();

        string PackPath { get; }

        System.IO.Stream Open(string path);

        /// <summary>
        /// Whether <paramref name="path"/> is present, without reading it.
        /// </summary>
        bool Exists(string path);

        /// <summary>
        /// Opens at most <paramref name="maxBytes"/> from the start of
        /// <paramref name="path"/>, for callers that only need a header.
        /// </summary>
        System.IO.Stream OpenPrefix(string path, int maxBytes);

        IEnumerable<string> Files { get; }
    }
}
