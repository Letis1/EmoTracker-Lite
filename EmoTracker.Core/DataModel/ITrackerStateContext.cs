namespace EmoTracker.Core.DataModel
{
    public interface ITrackerStateContext : IModelResolver
    {
        IScriptManager Scripts { get; }
    }
}
