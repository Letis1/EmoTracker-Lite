using EmoTracker.Core;
using System;
using System.Threading.Tasks;
using Xunit;

namespace EmoTracker.Data.Tests.Core;

public class AsyncDelegateCommandTests
{
    [Fact]
    public void The_command_is_disabled_until_its_task_finishes()
    {
        var running = new TaskCompletionSource();
        var command = new AsyncDelegateCommand(_ => running.Task, _ => { });

        command.Execute(null);
        Assert.False(command.CanExecute(null));

        running.SetResult();
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void A_failure_after_an_await_is_reported_and_the_command_works_again()
    {
        var running = new TaskCompletionSource();
        Exception? reported = null;
        var command = new AsyncDelegateCommand(_ => running.Task, e => reported = e);

        command.Execute(null);
        var failure = new InvalidOperationException("disk full");
        running.SetException(failure);

        Assert.Same(failure, reported);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void A_failure_before_the_first_await_is_reported_too()
    {
        Exception? reported = null;
        var command = new AsyncDelegateCommand(_ => throw new InvalidOperationException(), e => reported = e);

        command.Execute(null);

        Assert.IsType<InvalidOperationException>(reported);
        Assert.True(command.CanExecute(null));
    }
}
