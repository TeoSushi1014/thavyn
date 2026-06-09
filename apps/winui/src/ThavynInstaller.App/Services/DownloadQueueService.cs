using System.Collections.ObjectModel;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class DownloadQueueService
{
    public event EventHandler? QueueChanged;

    public ObservableCollection<DownloadQueueItem> Items { get; } = [];

    public bool Contains(InstallProductKind productKind) =>
        Items.Any(item => item.ProductKind == productKind);

    public DownloadQueueItem? Find(InstallProductKind productKind) =>
        Items.FirstOrDefault(item => item.ProductKind == productKind);

    public bool Add(InstallProduct product)
    {
        if (!product.IsReady)
        {
            return false;
        }

        if (Contains(product.Kind))
        {
            return true;
        }

        Items.Add(new DownloadQueueItem(product));
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Remove(InstallProductKind productKind)
    {
        DownloadQueueItem? item = Items.FirstOrDefault(
            candidate => candidate.ProductKind == productKind);

        if (item is null || !item.CanRemove)
        {
            return false;
        }

        Items.Remove(item);
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void NotifyStateChanged() =>
        QueueChanged?.Invoke(this, EventArgs.Empty);
}
