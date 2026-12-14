using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Ookii.Dialogs.Wpf;
using pdf_jpg.Services;

namespace pdf_jpg;

public partial class MainWindow : Window
{
    private readonly PdfConversionService _conversionService;
    private readonly List<string> _imagePaths = [];
    private string? _pdfPath;
    private readonly string _settingsFilePath =
        Path.Combine(AppContext.BaseDirectory, "last-output-folder.txt");
    private readonly string _windowPositionFilePath =
        Path.Combine(AppContext.BaseDirectory, "window-position.txt");

    public MainWindow()
    {
        InitializeComponent();
        _conversionService = new PdfConversionService();
        PdfToJpgButton.Checked += ConversionModeButton_Checked;
        ImageToPdfButton.Checked += ConversionModeButton_Checked;
        UpdateInputMode();

        LoadLastOutputFolder();
        LoadWindowPosition();
    }

    private void LoadLastOutputFolder()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return;
            }

            string path = File.ReadAllText(_settingsFilePath).Trim();
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                OutputFolderTextBox.Text = path;
            }
        }
        catch
        {
            // 読み込み失敗時は無視（アプリは継続）
        }
    }

    private void SaveLastOutputFolder(string folderPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return;
            }

            string? dir = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(_settingsFilePath, folderPath);
        }
        catch
        {
            // 保存失敗時は無視（アプリは継続）
        }
    }

    private void LoadWindowPosition()
    {
        try
        {
            if (!File.Exists(_windowPositionFilePath))
            {
                return;
            }

            string[] position = File.ReadAllLines(_windowPositionFilePath);
            if (position.Length != 2 ||
                !double.TryParse(position[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double left) ||
                !double.TryParse(position[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double top) ||
                !double.IsFinite(left) ||
                !double.IsFinite(top) ||
                !IsWindowPositionVisible(left, top))
            {
                return;
            }

            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        catch
        {
            // 読み込み失敗時は無視（アプリは継続）
        }
    }

    private bool IsWindowPositionVisible(double left, double top)
    {
        double virtualScreenRight = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth;
        double virtualScreenBottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

        return left >= SystemParameters.VirtualScreenLeft &&
               top >= SystemParameters.VirtualScreenTop &&
               left + Width <= virtualScreenRight &&
               top + Height <= virtualScreenBottom;
    }

    private void SaveWindowPosition()
    {
        try
        {
            double left = Left;
            double top = Top;

            if (WindowState != WindowState.Normal)
            {
                Rect restoreBounds = RestoreBounds;
                left = restoreBounds.Left;
                top = restoreBounds.Top;
            }

            if (!double.IsFinite(left) || !double.IsFinite(top))
            {
                return;
            }

            string? dir = Path.GetDirectoryName(_windowPositionFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(
                _windowPositionFilePath,
                $"{left.ToString(CultureInfo.InvariantCulture)}{Environment.NewLine}{top.ToString(CultureInfo.InvariantCulture)}");
        }
        catch
        {
            // 保存失敗時は無視（アプリは継続）
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveWindowPosition();
    }

    private bool IsImageToPdfMode => ImageToPdfButton.IsChecked == true;

    private void ConversionModeButton_Checked(object sender, RoutedEventArgs e)
    {
        UpdateInputMode();
    }

    private void UpdateInputMode()
    {
        if (InputLabelTextBlock is null || InputFilesTextBox is null || ConvertButton is null)
        {
            return;
        }

        if (IsImageToPdfMode)
        {
            InputLabelTextBlock.Text = "画像ファイル（複数選択可）：";
            ConvertButton.Content = "PDFに変換";
            InputFilesTextBox.Text = _imagePaths.Count > 0
                ? string.Join(Environment.NewLine, _imagePaths)
                : "ここに画像をドラッグドロップ";
            InputFilesTextBox.Foreground = _imagePaths.Count > 0
                ? System.Windows.Media.Brushes.Black
                : System.Windows.Media.Brushes.Gray;
        }
        else
        {
            InputLabelTextBlock.Text = "PDFファイル：";
            ConvertButton.Content = "JPGに変換";
            InputFilesTextBox.Text = _pdfPath ?? "ここにPDFをドラッグドロップ";
            InputFilesTextBox.Foreground = _pdfPath is not null
                ? System.Windows.Media.Brushes.Black
                : System.Windows.Media.Brushes.Gray;
        }
    }

    private bool IsSupportedInputFile(string path)
    {
        if (IsImageToPdfMode)
        {
            return Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff" => true,
                _ => false
            };
        }

        return path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
    }

    private bool AreValidInputFiles(string[] files)
    {
        if (IsImageToPdfMode)
        {
            if (files.Length == 0)
            {
                return false;
            }

            foreach (string file in files)
            {
                if (!IsSupportedInputFile(file))
                {
                    return false;
                }
            }

            return true;
        }

        return files.Length == 1 && IsSupportedInputFile(files[0]);
    }

    private void SetInputFiles(string[] files)
    {
        if (!AreValidInputFiles(files))
        {
            return;
        }

        if (IsImageToPdfMode)
        {
            _imagePaths.Clear();
            _imagePaths.AddRange(files);
        }
        else
        {
            _pdfPath = files[0];
        }

        UpdateInputMode();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && AreValidInputFiles(files))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            SetInputFiles(files);
        }

        e.Handled = true;
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = IsImageToPdfMode
                ? "画像ファイル (*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff)|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff"
                : "PDFファイル (*.pdf)|*.pdf",
            Title = IsImageToPdfMode ? "画像ファイルを選択" : "PDFファイルを選択",
            Multiselect = IsImageToPdfMode
        };

        if (dialog.ShowDialog() == true)
        {
            SetInputFiles(dialog.FileNames);
        }
    }

    private void OutputFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new VistaFolderBrowserDialog
        {
            Description = "出力先フォルダを選択してください"
        };

        if (dialog.ShowDialog(this) == true)
        {
            OutputFolderTextBox.Text = dialog.SelectedPath;
            SaveLastOutputFolder(dialog.SelectedPath);
        }
    }

    private async void ConvertButton_Click(object sender, RoutedEventArgs e)
    {
        bool imageToPdf = IsImageToPdfMode;
        string? pdfPath = _pdfPath;
        string[] imagePaths = _imagePaths.ToArray();
        string outputFolder = OutputFolderTextBox.Text;

        if (imageToPdf ? imagePaths.Length == 0 : string.IsNullOrWhiteSpace(pdfPath))
        {
            MessageBox.Show(
                imageToPdf ? "画像ファイルを選択してください。" : "PDFファイルを選択してください。",
                "確認",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(outputFolder))
        {
            MessageBox.Show("出力先フォルダを選択してください。", "確認", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ConvertButton.IsEnabled = false;
        StatusTextBlock.Text = "変換中...";

        try
        {
            if (imageToPdf)
            {
                string baseName = Path.GetFileNameWithoutExtension(imagePaths[0]);
                string suffix = imagePaths.Length > 1 ? "_combined" : string.Empty;
                string outputPdfPath = Path.Combine(outputFolder, $"{baseName}{suffix}.pdf");
                await _conversionService.ConvertImagesToPdfAsync(imagePaths, outputPdfPath);
            }
            else
            {
                await _conversionService.ConvertPdfToJpgAsync(pdfPath!, outputFolder);
            }

            StatusTextBlock.Text = "✓ 変換完了しました！";
            MessageBox.Show("変換が完了しました。", "完了", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = "✗ エラーが発生しました";
            MessageBox.Show($"エラー: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ConvertButton.IsEnabled = true;
        }
    }

    private void InputFilesTextBox_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && AreValidInputFiles(files))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void InputFilesTextBox_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            SetInputFiles(files);
        }

        e.Handled = true;
    }

    // ---- 出力フォルダ テキストボックス用 D&D ----

    private void OutputFolderTextBox_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files.Length > 0 && System.IO.Directory.Exists(files[0]))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
                return;
            }
        }
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OutputFolderTextBox_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files.Length > 0 && System.IO.Directory.Exists(files[0]))
            {
                OutputFolderTextBox.Text = files[0];
                SaveLastOutputFolder(files[0]);
            }
        }
        e.Handled = true;
    }
}