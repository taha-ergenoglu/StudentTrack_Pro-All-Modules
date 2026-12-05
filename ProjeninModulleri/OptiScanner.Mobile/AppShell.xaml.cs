using OptiScanner.Mobile.Pages;

namespace OptiScanner.Mobile
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            Routing.RegisterRoute(nameof(PendingScansPage), typeof(PendingScansPage));
            Routing.RegisterRoute(nameof(ManualReviewPage), typeof(ManualReviewPage));
        }
    }
}
