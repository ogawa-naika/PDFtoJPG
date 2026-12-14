using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ImageMagick;

namespace pdf_jpg.Services;

public class PdfConversionService
{
    private const int DPI = 300;
    private const int JPEG_QUALITY = 90;

    public async Task ConvertPdfToJpgAsync(string pdfPath, string outputFolder)
    {
        if (!File.Exists(pdfPath))
            throw new FileNotFoundException($"PDFファイルが見つかりません: {pdfPath}");

        if (!Directory.Exists(outputFolder))
            throw new DirectoryNotFoundException($"出力先フォルダが見つかりません: {outputFolder}");

        await Task.Run(() => ExecuteConversion(pdfPath, outputFolder));
    }

    public async Task ConvertImagesToPdfAsync(IReadOnlyList<string> imagePaths, string outputPdfPath)
    {
        if (imagePaths is null || imagePaths.Count == 0)
            throw new ArgumentException("1つ以上の画像ファイルを指定してください。", nameof(imagePaths));

        foreach (string imagePath in imagePaths)
        {
            if (!File.Exists(imagePath))
                throw new FileNotFoundException($"画像ファイルが見つかりません: {imagePath}");
        }

        string? outputFolder = Path.GetDirectoryName(outputPdfPath);
        if (string.IsNullOrWhiteSpace(outputFolder) || !Directory.Exists(outputFolder))
            throw new DirectoryNotFoundException($"出力先フォルダが見つかりません: {outputFolder}");

        if (File.Exists(outputPdfPath))
            throw new IOException($"出力先に同名のPDFファイルがすでにあります: {outputPdfPath}");

        string[] inputPaths = [.. imagePaths];
        await Task.Run(() => ExecuteImagesToPdf(inputPaths, outputPdfPath));
    }

    private void ExecuteConversion(string pdfPath, string outputFolder)
    {
        string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(pdfPath);

        var settings = new MagickReadSettings
        {
            Density = new Density(DPI, DPI),
            Format = MagickFormat.Pdf,
        };

        try
        {
            using (var images = new MagickImageCollection())
            {
                images.Read(pdfPath, settings);

                int pageCount = images.Count;

                for (int i = 0; i < pageCount; i++)
                {
                    var image = images[i];
                    image.BackgroundColor = MagickColors.White;
                    image.Alpha(AlphaOption.Remove);
                    image.Format = MagickFormat.Jpeg;
                    image.Quality = JPEG_QUALITY;

                    string outputFileName = pageCount == 1
                        ? $"{fileNameWithoutExtension}.jpg"
                        : $"{fileNameWithoutExtension}_page{i + 1}.jpg";

                    string outputPath = Path.Combine(outputFolder, outputFileName);
                    image.Write(outputPath);
                }
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"PDF変換処理でエラーが発生しました: {ex.Message}", ex);
        }
    }

    private void ExecuteImagesToPdf(string[] imagePaths, string outputPdfPath)
    {
        try
        {
            using var images = new MagickImageCollection();
            foreach (string imagePath in imagePaths)
            {
                images.Read(imagePath);
            }

            images.Write(outputPdfPath, MagickFormat.Pdf);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"画像からPDFへの変換処理でエラーが発生しました: {ex.Message}", ex);
        }
    }
}