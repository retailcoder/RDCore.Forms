namespace RDCore.Forms.Model;

/// <summary>
/// Gives the picture of a file that a form's document names by its path, such as <c>assets/app.ico</c>. RDForms opens no such file itself: whoever reads
/// the document knows the folder of its project, and which files may be opened.
/// </summary>
/// <remarks>
/// <para>
/// The document can be someone else's, so the path can be any text. Refuse one that is not under the project's folder before any call to the file system:
/// <see cref="RDCore.SDK.Workspace.ProjectFilePaths.FileOf"/> does, and <see cref="RDCore.SDK.Workspace.ProjectFilePaths.MessageOf"/> says why.
/// A picture is at most <see cref="RDCore.SDK.Workspace.Pictures.PictureHeader.MaxBytes"/> bytes, so a larger file need not be read.
/// </para>
/// <para>
/// It is asked once for each path of a document, each time the document is read. It does not throw. One that gives the same array as long as the file is
/// the same saves a designer from decoding the picture again at each edit.
/// </para>
/// </remarks>
/// <param name="path">The path, as the document writes it.</param>
/// <param name="problem">
/// Why there is no picture, as a sentence for the user that names the path: the read reports it. <see langword="null"/> where there is one, or where
/// nothing is to be reported.
/// </param>
/// <returns>The bytes of the file, or <see langword="null"/> where there is no picture.</returns>
public delegate byte[]? FormPictureOpener(string path, out string? problem);
