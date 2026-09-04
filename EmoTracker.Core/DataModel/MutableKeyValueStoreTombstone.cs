namespace EmoTracker.Core.DataModel
{
    public sealed class MutableKeyValueStoreTombstone
    {
        public static readonly MutableKeyValueStoreTombstone Instance = new MutableKeyValueStoreTombstone();
        private MutableKeyValueStoreTombstone() { }
    }
}
