namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// Reads a project file (.mpp all versions, MSPDI .xml) into the transport model (FR-2.2).
/// Implemented in Infrastructure (MPXJ.Net); §9 port.
/// </summary>
public interface IProjectFileReader
{
    /// <summary>Reads the file at <paramref name="path"/>. Never returns null; throws on unreadable files.</summary>
    ProjectFileModel Read(string path);
}
