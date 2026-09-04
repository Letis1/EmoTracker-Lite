using EmoTracker.Core;
using EmoTracker.Data.Media;
using System.Collections.Generic;

namespace EmoTracker.Data.Items
{
    public class StaticItem : ItemBase
    {
        CodeProvider mCodeProvider = new CodeProvider();

        public StaticItem()
        {
            Capturable = false;
        }

        public StaticItem(Sessions.TrackerState state)
        {
            Capturable = false;
            OwnerState = state;
        }

        public override bool CanProvideCode(string code)
        {
            return mCodeProvider.ProvidesCode(code);
        }

        public override IEnumerable<string> GetAllProvidedCodes() => mCodeProvider.ProvidedCodes;

        public override void OnLeftClick()
        {
        }

        public override void OnRightClick()
        {
        }

        public override uint ProvidesCode(string code)
        {
            if (mCodeProvider.ProvidesCode(code))
                return 1;

            return 0;
        }

        public override void AdvanceToCode(string code = null)
        {
        }

        internal void InitializePack(ImageReference icon, string codes)
        {
            Icon = icon;
            mCodeProvider.AddCodes(codes);
        }

    }
}
