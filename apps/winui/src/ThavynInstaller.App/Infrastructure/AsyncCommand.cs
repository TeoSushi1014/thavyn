using System.Diagnostics;
using System.Windows.Input;

namespace ThavynInstaller.App.Infrastructure;

public sealed class AsyncCommand : ICommand
{
    private readonly Func<CancellationToken, Task> _execute;
    private CancellationTokenSource? _cancellationTokenSource;
    private bool _isRunning;

    public AsyncCommand(Func<CancellationToken, Task> execute)
    {
        _execute = execute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isRunning;

    public async void Execute(object? parameter)
    {
        try
        {
            await ExecuteAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Refresh command failed: {exception.GetType().Name}");
        }
    }

    public async Task ExecuteAsync()
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        _cancellationTokenSource = new CancellationTokenSource();
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            await _execute(_cancellationTokenSource.Token);
        }
        finally
        {
            _cancellationTokenSource.Dispose();
            _cancellationTokenSource = null;
            _isRunning = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Cancel() => _cancellationTokenSource?.Cancel();
}
