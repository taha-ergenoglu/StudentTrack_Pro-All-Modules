using System.Collections.ObjectModel;
using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile.Pages
{
    public partial class PendingScansPage : ContentPage
    {
        private readonly PendingScanStore _scanStore;
        private readonly ObservableCollection<PendingScanSelectableItem> _pendingItems = new();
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
                    _pendingItems.Add(new PendingScanSelectableItem(record, RefreshToolbarState));
                }

                RefreshToolbarState();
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

        private void RefreshToolbarState()
        {
            int totalCount = _pendingItems.Count;
            int selectedCount = 0;

            foreach (PendingScanSelectableItem item in _pendingItems)
            {
                if (item.IsSelected)
                    selectedCount++;
            }

            LblTotalPending.Text = $"{totalCount} Kayıt";
            PnlBulkActions.IsVisible = totalCount > 0;

            if (totalCount == 0)
                return;

            bool allSelected = selectedCount == totalCount;
            BtnToggleSelectAll.Text = allSelected ? "Seçimi Temizle" : "Tümünü Seç";

            if (selectedCount > 0)
            {
                LblSelectionStatus.Text = $"{selectedCount} kart seçildi";
                LblSelectionStatus.TextColor = Color.FromArgb("#FFAB91");
                BtnDeleteSelected.Text = $"Seçilenleri Sil ({selectedCount})";
                BtnDeleteSelected.IsEnabled = true;
                BtnDeleteSelected.Opacity = 1.0;
            }
            else
            {
                LblSelectionStatus.Text = "Kart seçilmedi";
                LblSelectionStatus.TextColor = Color.FromArgb("#9E9E9E");
                BtnDeleteSelected.Text = "Seçilenleri Sil";
                BtnDeleteSelected.IsEnabled = false;
                BtnDeleteSelected.Opacity = 0.45;
            }
        }

        private void OnCardHeaderTapped(object? sender, TappedEventArgs e)
        {
            if (e.Parameter is PendingScanSelectableItem item)
            {
                item.IsSelected = !item.IsSelected;
            }
        }

        private void BtnToggleSelectAll_Clicked(object? sender, EventArgs e)
        {
            if (_isBusy || _pendingItems.Count == 0)
                return;

            bool shouldSelectAll = _pendingItems.Any(x => !x.IsSelected);
            foreach (PendingScanSelectableItem item in _pendingItems)
            {
                item.SetSelectedSilent(shouldSelectAll);
            }

            RefreshToolbarState();
        }

        private async void BtnDeleteSelected_Clicked(object? sender, EventArgs e)
        {
            List<PendingScanSelectableItem> selectedItems = _pendingItems
                .Where(x => x.IsSelected)
                .ToList();

            await ConfirmAndDeleteItemsAsync(selectedItems);
        }

        private async void BtnInspect_Clicked(object? sender, EventArgs e)
        {
            if (sender is Button { CommandParameter: PendingScanSelectableItem selectedItem })
            {
                await NavigateToReviewAsync(selectedItem.Id);
            }
        }

        private async void BtnDelete_Clicked(object? sender, EventArgs e)
        {
            if (sender is Button { CommandParameter: PendingScanSelectableItem selectedItem })
            {
                await ConfirmAndDeleteItemsAsync(new[] { selectedItem });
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

        private async Task ConfirmAndDeleteItemsAsync(IReadOnlyList<PendingScanSelectableItem> itemsToDelete)
        {
            if (_isBusy || itemsToDelete.Count == 0)
                return;

            string confirmationMessage = itemsToDelete.Count == 1
                ? $"Öğrenci: {itemsToDelete[0].DisplayStudentNo}\nBu optik form kaydı ve görseli kalıcı olarak silinecek. Onaylıyor musunuz?"
                : $"Seçilen {itemsToDelete.Count} adet optik form kaydı ve görselleri kalıcı olarak silinecek. Onaylıyor musunuz?";

            string acceptText = itemsToDelete.Count == 1
                ? "Sil"
                : $"Tümünü Sil ({itemsToDelete.Count})";

            bool confirmed = await DisplayAlert(
                itemsToDelete.Count == 1 ? "Kaydı Sil" : "Toplu Silme Onayı",
                confirmationMessage,
                acceptText,
                "Vazgeç");

            if (!confirmed)
                return;

            _isBusy = true;
            try
            {
                foreach (PendingScanSelectableItem item in itemsToDelete)
                {
                    await _scanStore.DeleteAsync(item.Id);
                    _pendingItems.Remove(item);
                }

                RefreshToolbarState();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Silme Hatası", $"Silme işlemi sırasında hata oluştu: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }
    }
}
