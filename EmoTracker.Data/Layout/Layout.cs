using EmoTracker.Core;
using EmoTracker.Data.Layout.Schema;
using System;
using System.IO;
using EmoTracker.Data.Packages;

#pragma warning disable CS0618

namespace EmoTracker.Data.Layout
{
    public class Layout : ModelTypeBase
    {
        LayoutItem mRoot;

        public LayoutItem Root
        {
            get { return mRoot; }
            private set { SetProperty(ref mRoot, value); }
        }

        public override void Dispose()
        {
            DisposeObjectAndDefault(ref mRoot);
            base.Dispose();
        }

        public bool Load(Stream stream, GamePack package)
        {
            try
            {
                using (StreamReader reader = new StreamReader(stream))
                {
                    LayoutElementDto element = LayoutSchema.ParseElement(reader.ReadToEnd());
                    if (element == null)
                        return false;

                    return Load(element, package) && Root != null;
                }
            }
            catch (Exception e)
            {
                (this.OwnerState?.Scripts)?.OutputException(e);
            }

            return false;
        }

        internal bool Load(LayoutElementDto dto, GamePack package)
        {
            if (dto == null)
                return false;

            Root = LayoutMaterializer.Materialize(dto, package, this.OwnerState);
            return Root != null;
        }

        public void Clear()
        {
            Root = null;
        }
    }
}
