using LostFoundPetReporter.API.Services.BackgroundServices;
using LostFoundPetReporter.CoreDb.Models;


namespace LostFoundPetReporter.Services.BackgroundServices
{
    public interface IExtFileService
    {
        Task ProcessFilesAsync(Report report, CancellationToken cancellationToken = default);
    }

    public class ExtFileService : IExtFileService
    {
        private readonly IFileStorageService _fileStorage;
        private readonly IReportService _reports;


        public ExtFileService(IFileStorageService fileStorage, ReportService reports)  
        {
            _fileStorage = fileStorage;
            _reports = reports;
        }

        

        public async Task ProcessFilesAsync(Report report, ICollection<string> Base64Files, CancellationToken ct)    
        {

            string[] base64FilesArr = Base64Files.ToArray();

            int counter = 1;
            foreach (string file in base64FilesArr)
            {
                string fileName = $"report{DateTime.Now:ddMMyyHHmmss}_{counter}.jpg";
                var storedFile = await _fileStorage.SaveBase64Async(file, fileName, ct);
                var extfile = new ExtFile
                {
                    Id = 0,
                    ReportNavigation = report,
                    FilePath = storedFile.FilePath,
                    FileName = storedFile.FileName,
                    Description = storedFile.FileType
                };

                _reports.AddExtFile(extfile, ct);

                counter++;
            }

           
        }
    }
}