namespace SmartExplorer.Shell.Services;

public interface IShellService
{
    void OpenFile(string fullPath);
    void RevealInExplorer(string fullPath);
    bool MoveToRecycleBin(string fullPath);
}