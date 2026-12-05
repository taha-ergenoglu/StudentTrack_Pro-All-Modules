using System.Collections.ObjectModel;
using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile.Pages
{
    public partial class PendingScansPage : ContentPage
    {
        private readonly PendingScanStore _scanStore;
        private readonly ObservableCollection<PendingOpticalScan> _pendingItems = new();
        private bool _isBusy;

        public PendingScansPage(PendingScanStore scanStore)
        {
            InitializeComponent();
            _scanStore = scanStore;
            CvPendingScans.ItemsSource = _pendingItems;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadPendingScansAsync();
        }

        private async Task LoadPendingScansAsync()
        {
            if (_isBusy)
                return;

            _isBusy = true;
            try
            {
                List<PendingOpticalScan> records = await _scanStore.GetPendingAsync();

                _pendingItems.Clear();
                foreach (PendingOpticalScan record in records)
                {
                    _pendingItems.Add(record);
                }

                UpdateHeaderCount();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Yükleme Hatası", $"Askıdaki kayıtlar okunamadı: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void UpdateHeaderCount()
        {
            LblTotalPending.Text = $"{_pendingItems.Count} Kayıt";
        }

        private async void BtnInspect_Clicked(object? sender, EventArgs e)
        {
            if (sender is Button { CommandParameter: PendingOpticalScan selectedScan })
            {
                await NavigateToReviewAsync(selectedScan.Id);
            }
        }

        private async void BtnDelete_Clicked(object? sender, EventArgs e)
        {
            if (sender is Button { CommandParameter: PendingOpticalScan selectedScan })
            {
                await ConfirmAndDeleteAsync(selectedScan);
            }
        }

        private async Task NavigateToReviewAsync(Guid scanId)
        {
            if (_isBusy)
                return;

            _isBusy = true;
            try
            {
                await Shell.Current.GoToAsync($"{nameof(ManualReviewPage)}?id={scanId}");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task ConfirmAndDeleteAsync(PendingOpticalScan scan)
        {
            if (_isBusy)
                return;

            bool confirmed = await DisplayAlert(
                "Kaydı Sil",
                $"Öğrenci: {scan.DisplayStudentNo}\nBu optik form kaydı ve görseli kalıcı olarak silinecek. Onaylıyor musunuz?",
                "Sil",
                "Vazgeç");

            if (!confirmed)
                return;

            _isBusy = true;
            try
            {
                await _scanStore.DeleteAsync(scan.Id);
                _pendingItems.Remove(scan);
                UpdateHeaderCount();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Silme Hatası", $"Kayıt silinemedi: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }
    }
}
