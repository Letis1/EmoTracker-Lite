#nullable enable
using System;
using System.Threading.Tasks;
using EmoTracker.Core;
using Xunit;

namespace EmoTracker.Data.Tests.Core;

public class AsyncDelegateCommandTests
{
    [Fact]
    public void The_command_is_disabled_until_its_task_finishes()
    {
        TaskCompletionSource running = new TaskCompletionSource();
        AsyncDelegateCommand command = new AsyncDelegateCommand(_ => running.Task, _ => { });

        command.Execute(null);
        Assert.False(command.CanExecute(null));

        running.SetResult();
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void A_failure_after_an_await_is_reported_and_the_command_works_again()
    {
        TaskCompletionSource running = new TaskCompletionSource();
        Exception? reported = null;
        AsyncDelegateCommand command = new AsyncDelegateCommand(_ => running.Task, e => reported = e);

        command.Execute(null);
        InvalidOperationException failure = new InvalidOperationException("disk full");
        running.SetException(failure);

        Assert.Same(failure, reported);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void A_failure_before_the_first_await_is_reported_too()
    {
        Exception? reported = null;
        AsyncDelegateCommand command = new AsyncDelegateCommand(_ => throw new InvalidOperationException(), e => reported = e);

        command.Execute(null);

        Assert.IsType<InvalidOperationException>(reported);
        Assert.True(command.CanExecute(null));
    }
}
