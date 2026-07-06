namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// Writes the transport model to a project file (FR-8.1/8.2). Implementations are
/// interchangeable (MSPDI XML free path, Aspose .mpp later) and verified by the same
/// §10.3 round-trip harness; §9 port.
/// </summary>
public interface IProjectFileWriter
{
    /// <summary>Writes <paramref name="model"/> to <paramref name="path"/>, overwriting any existing file.</summary>
    void Write(ProjectFileModel model, string path);
}
