using System;
using System.Collections.Generic;
using System.ComponentModel;
namespace Parallox;
public class AccountItem : INotifyPropertyChanged {
    public Guid Id { get; set; } = Guid.NewGuid();
    private string _name = "";
    private string _note = "";
    private string _savedText = "";
    private int _fpsLimit = 0;
    private int _graphicsLevel = -1;
    private bool _isRunning = false;
    private bool _isMain = false;
    private bool _isMuted = false;
    private bool _isSmallWindow = false;
    [System.Text.Json.Serialization.JsonIgnore] private bool _hideUsername = false;
    [System.Text.Json.Serialization.JsonIgnore] private int _displayIndex = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayName => SettingsManager.MaskUsername(_name, _displayIndex, _hideUsername);

    internal void SetMask(bool hide, int oneBasedIndex) {
        if (_hideUsername == hide && _displayIndex == oneBasedIndex) return;
        _hideUsername = hide;
        _displayIndex = oneBasedIndex;
        OnPropertyChanged("DisplayName");
        OnPropertyChanged("RowToolTip");
    }

    public string Name {
        get { return _name; }
        set { _name = value; OnPropertyChanged("Name"); OnPropertyChanged("DisplayName"); OnPropertyChanged("RowToolTip"); }
    }

    public string Note {
        get { return _note; }
        set { _note = value; OnPropertyChanged("Note"); NotifyMetaChanged(); }
    }

    public string SavedText {
        get { return _savedText; }
        set { _savedText = value; OnPropertyChanged("SavedText"); OnPropertyChanged("RowToolTip"); }
    }

    public int FpsLimit {
        get { return _fpsLimit; }
        set { _fpsLimit = value; OnPropertyChanged("FpsLimit"); NotifyMetaChanged(); }
    }

    public int GraphicsLevel {
        get { return _graphicsLevel; }
        set { _graphicsLevel = value; OnPropertyChanged("GraphicsLevel"); NotifyMetaChanged(); }
    }

    private void NotifyMetaChanged() {
        OnPropertyChanged("SubLabel");
        OnPropertyChanged("HasSubLabel");
        OnPropertyChanged("HasMainSeparator");
        OnPropertyChanged("HasMetaText");
        OnPropertyChanged("HasRowMeta");
        OnPropertyChanged("RowToolTip");
    }
    private string GraphicsLabel {
        get { return _graphicsLevel == 0 ? "Gfx Auto" : "Gfx " + _graphicsLevel; }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsRunning {
        get { return _isRunning; }
        set { _isRunning = value; OnPropertyChanged("IsRunning"); OnPropertyChanged("RowToolTip"); }
    }

    public bool IsMain {
        get { return _isMain; }
        set {
            _isMain = value;
            OnPropertyChanged("IsMain");
            OnPropertyChanged("HasMainSeparator");
            OnPropertyChanged("HasMetaText");
            OnPropertyChanged("HasRowMeta");
            OnPropertyChanged("RowToolTip");
        }
    }

    public bool IsMuted {
        get { return _isMuted; }
        set { _isMuted = value; OnPropertyChanged("IsMuted"); OnPropertyChanged("HasRowMeta"); OnPropertyChanged("RowToolTip"); }
    }

    public bool IsSmallWindow {
        get { return _isSmallWindow; }
        set { _isSmallWindow = value; OnPropertyChanged("IsSmallWindow"); OnPropertyChanged("HasRowMeta"); OnPropertyChanged("RowToolTip"); }
    }

    // Metadata text excludes the Main badge so the UI can color Main and details separately.
    public string SubLabel {
        get {
            List<string> parts = new List<string>();
            if (_fpsLimit > 0) parts.Add(_fpsLimit + " FPS");
            if (_graphicsLevel >= 0) parts.Add(GraphicsLabel);
            if (!string.IsNullOrWhiteSpace(_note)) parts.Add(_note.Trim());
            return string.Join(" \u00B7 ", parts);
        }
    }

    public bool HasSubLabel {
        get { return _fpsLimit > 0 || _graphicsLevel >= 0 || !string.IsNullOrWhiteSpace(_note); }
    }

    public bool HasMainSeparator {
        get { return _isMain && HasSubLabel; }
    }

    public bool HasMetaText {
        get { return _isMain || HasSubLabel; }
    }

    public bool HasRowMeta {
        get { return HasMetaText || _isMuted || _isSmallWindow; }
    }

    public string RowToolTip {
        get {
            List<string> lines = new List<string>();
            lines.Add(_isMain ? (DisplayName + " (Main)") : DisplayName);
            if (!string.IsNullOrWhiteSpace(_savedText)) lines.Add(_savedText);
            List<string> tags = new List<string>();
            if (_isRunning) tags.Add("Running");
            if (_fpsLimit > 0) tags.Add("FPS cap: " + _fpsLimit);
            if (_graphicsLevel >= 0) tags.Add(GraphicsLabel);
            if (_isMuted) tags.Add("Audio muted");
            if (_isSmallWindow) tags.Add("Small Window");
            if (tags.Count > 0) lines.Add(string.Join(" \u00B7 ", tags));
            if (!string.IsNullOrWhiteSpace(_note)) lines.Add("Note: " + _note.Trim());
            return string.Join("\n", lines);
        }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    private void OnPropertyChanged(string prop) {
        var h = PropertyChanged;
        if (h != null) h(this, new PropertyChangedEventArgs(prop));
    }
}
