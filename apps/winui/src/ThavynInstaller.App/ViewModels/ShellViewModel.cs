using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App.ViewModels;

public sealed class ShellViewModel
{
    public string ProductName => AppConstants.ProductName;

    public string DevelopmentStatus => "Bản khung an toàn";
}
