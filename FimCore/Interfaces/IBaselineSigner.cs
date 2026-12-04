namespace FimCore.Interfaces
{
    public interface IBaselineSigner
    {
        void SignFile(string filePath);
        bool VerifyFile(string filePath);
    }
}