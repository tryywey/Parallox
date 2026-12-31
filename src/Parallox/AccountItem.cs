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

    public string Name {
        get { return _name; }
        set { _name = value; OnPropertyChanged("Name"); OnPropertyChanged("RowToolTip"); }
    }

    public string Note {
        get { return _note; }
        set { _note = value; OnPropertyChanged("Note"); OnPropertyChanged("SubLabel"); OnPropertyChanged("HasSubLabel"); OnPropertyChanged("RowToolTip"); }
    }

    public string SavedText {
        get { return _savedText; }
        set { _savedText = value; OnPropertyChanged("SavedText"); OnPropertyChanged("RowToolTip"); }
    }

    public int FpsLimit {
        get { return _fpsLimit; }
        set { _fpsLimit = value; OnPropertyChanged("FpsLimit"); OnPropertyChanged("SubLabel"); OnPropertyChanged("HasSubLabel"); OnPropertyChanged("RowToolTip"); }
    }

    public int GraphicsLevel {
        get { return _graphicsLevel; }
        set {
            _graphicsLevel = value;
            OnPropertyChanged("GraphicsLevel");
            OnPropertyChanged("SubLabel");
            OnPropertyChanged("HasSubLabel");
            OnPropertyChanged("RowToolTip");
        }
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
        set { _isMain = value; OnPropertyChanged("IsMain"); OnPropertyChanged("SubLabel"); OnPropertyChanged("HasSubLabel"); OnPropertyChanged("RowToolTip"); }
    }

    public bool IsMuted {
        get { return _isMuted; }
        set { _isMuted = value; OnPropertyChanged("IsMuted"); OnPropertyChanged("SubLabel"); OnPropertyChanged("HasSubLabel"); OnPropertyChanged("RowToolTip"); }
    }

    public string SubLabel {
        get {
            List<string> parts = new List<string>();
            if (_isMain) parts.Add("Main");
            if (_fpsLimit > 0) parts.Add(_fpsLimit + " FPS");
            if (_graphicsLevel >= 0) parts.Add(GraphicsLabel);
            if (_isMuted) parts.Add("Muted");
            if (!string.IsNullOrWhiteSpace(_note)) parts.Add(_note.Trim());
            return string.Join(" \u00B7 ", parts);
        }
    }

    public bool HasSubLabel {
        get { return _isMain || _fpsLimit > 0 || _graphicsLevel >= 0 || _isMuted || !string.IsNullOrWhiteSpace(_note); }
    }

    public string RowToolTip {
        get {
            List<string> lines = new List<string>();
            lines.Add(_isMain ? (_name + " (Main)") : _name);
            if (!string.IsNullOrWhiteSpace(_savedText)) lines.Add(_savedText);
            List<string> tags = new List<string>();
            if (_isRunning) tags.Add("Running");
            if (_fpsLimit > 0) tags.Add("FPS cap: " + _fpsLimit);
            if (_graphicsLevel >= 0) tags.Add(GraphicsLabel);
            if (_isMuted) tags.Add("Audio muted");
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
