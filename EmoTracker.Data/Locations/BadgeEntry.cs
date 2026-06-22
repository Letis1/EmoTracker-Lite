using EmoTracker.Core.DataModel;
using EmoTracker.Data.Media;

namespace EmoTracker.Data.Locations
{
    public class BadgeEntry : ModelTypeBase
    {
                
        public string Key
        {
            get;
            set;
        }
        public ImageReference Image
        {
            get;
            set => SetProperty(ref field, value);
        }

        public double OffsetX
        {
            get;
            set => SetProperty(ref field, value);
        }

        public double OffsetY
        {
            get;
            set => SetProperty(ref field, value);
        }


        public BadgeEntry(string key, ImageReference image, double offsetX = 0, double offsetY = 0)
        {
            Key = key;
            Image = image;
            OffsetX = offsetX;
            OffsetY = offsetY;
        }

    }
}
