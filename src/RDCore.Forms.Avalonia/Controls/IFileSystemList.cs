namespace RDCore.Forms.Avalonia.Controls;

// What a DriveListBox, a DirListBox and a FileListBox share, as a program's code calls it: the window runs it through this.
internal interface IFileSystemList
{
    int ListCount { get; }

    int ListIndex { get; set; }

    string GetList(int index);

    void Refresh();
}
