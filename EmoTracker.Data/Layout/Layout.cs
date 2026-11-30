using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.Packages;
using System;
using System.IO;

#pragma warning disable CS0618

namespace EmoTracker.Data.Layout;

public class Layout : ModelTypeBase
{
    LayoutItem _root;

    public LayoutItem Root
    {
        get => _root;
        private set => SetProperty(ref _root, value);
    }

    public override void Dispose()
    {
        DisposeObjectAndDefault(ref _root);
        base.Dispose();
    }

    public bool Load(Stream stream, GamePack package)
    {
        try
        {
            using (var reader = new StreamReader(stream))
            {
                var element = LayoutSchema.ParseElement(reader.ReadToEnd());
                return element != null && Load(element, package) && Root != null;
            }
        }
        catch (Exception e)
        {
            (OwnerState?.Scripts)?.OutputException(e);
        }

        return false;
    }

    internal bool Load(LayoutElementDto dto, GamePack package)
    {
        if (dto == null) { return false; }

        Root = LayoutMaterializer.Materialize(dto, package, OwnerState);
        return Root != null;
    }

    public void Clear()
    {
        Root = null;
    }
}
