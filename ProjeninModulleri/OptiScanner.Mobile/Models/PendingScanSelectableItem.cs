using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OptiScanner.Mobile.Models
{
    /// <summary>
    /// Kalıcı veri modelini (PendingOpticalScan) arayüz durumlarıyla kirletmeden (SRP)
    /// liste ekranında çoklu seçim ve görsel vurgu durumunu yöneten hafif sarmalayıcı sınıf.
    /// </summary>
    public sealed class PendingScanSelectableItem : INotifyPropertyChanged
    {
        private static readonly Color DefaultCardBackground = Color.FromArgb("#FFFFFF");
        private static readonly Color SelectedCardBackground = Color.FromArgb("#F1F6FB");
        private static readonly Color DefaultCardStroke = Color.FromArgb("#DCE3EC");
        private static readonly Color SelectedCardStroke = Color.FromArgb("#2B5B84");

        private readonly Action? _onSelectionChanged;
        private bool _isSelected;

        public PendingScanSelectableItem(PendingOpticalScan scan, Action? onSelectionChanged = null)
        {
            ArgumentNullException.ThrowIfNull(scan);
            Scan = scan;
            _onSelectionChanged = onSelectionChanged;
        }

        public PendingOpticalScan Scan { get; }

        public Guid Id => Scan.Id;
        public string DisplayStudentNo => Scan.DisplayStudentNo;
        public string IssueBadgeText => Scan.IssueBadgeText;
        public string PrimaryWarningText => Scan.PrimaryWarningText;
        public string MetadataLine => $"{Scan.DisplayBooklet}  ·  {Scan.ExamBadgeText}  ·  {Scan.FormattedScanDate}";

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value)
                    return;

                SetSelectedCore(value);
                _onSelectionChanged?.Invoke();
            }
        }

        public Color CardBackgroundColor => _isSelected ? SelectedCardBackground : DefaultCardBackground;
        public Color CardStrokeColor => _isSelected ? SelectedCardStroke : DefaultCardStroke;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void SetSelectedSilent(bool isSelected)
        {
            if (_isSelected == isSelected)
                return;

            SetSelectedCore(isSelected);
        }

        private void SetSelectedCore(bool value)
        {
            _isSelected = value;
            OnPropertyChanged(nameof(IsSelected));
            OnPropertyChanged(nameof(CardBackgroundColor));
            OnPropertyChanged(nameof(CardStrokeColor));
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
