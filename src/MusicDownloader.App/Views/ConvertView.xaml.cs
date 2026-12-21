using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MusicDownloader.App.ViewModels;

namespace MusicDownloader.App.Views;

public partial class ConvertView : UserControl
{
    public ConvertView()
    {
        InitializeComponent();
    }

    private void SetHighlight(bool highlight)
    {
        if (highlight)
            DropZone.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        else
            DropZone.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
    }

    private void DropZone_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            SetHighlight(true);
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void DropZone_DragLeave(object sender, DragEventArgs e)
    {
        SetHighlight(false);
    }

    private void DropZone_Drop(object sender, DragEventArgs e)
    {
        SetHighlight(false);
        if (DataContext is ConvertViewModel vm && e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
            vm.AddFiles(files);
        e.Handled = true;
    }
}
