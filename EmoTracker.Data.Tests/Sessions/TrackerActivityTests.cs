#nullable enable
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public sealed class TrackerActivityTests
{
    [Fact]
    public void Ending_an_activity_restores_the_one_it_interrupted()
    {
        var activity = new TrackerActivity();

        using (activity.Begin("Running pack scripts"))
        {
            using (activity.Begin("Reading memory"))
            {
                Assert.Equal("Reading memory", activity.Current);
            }
            Assert.Equal("Running pack scripts", activity.Current);
        }
        Assert.Null(activity.Current);
    }
}
