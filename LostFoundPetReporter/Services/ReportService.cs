
using LostFoundPetReporter.API.Services;
using LostFoundPetReporter.API.Services.API;
using LostFoundPetReporter.API.Services.Authentication;
using LostFoundPetReporter.API.Services.BackgroundServices;
using LostFoundPetReporter.Services.BackgroundServices;
using Microsoft.AspNetCore.Identity;


namespace LostFoundPetReporter.Services
{

    public record ReportDto(string UserName, ReportType Type, Coordinate? Coordinate, ICollection<string> Base64Files, IDictionary<string, string>? AnimalDescriptions);


    public interface IReportService
    {
        Task<ServiceResult<ReportDto>> AddReport(ReportDto req, CancellationToken ct);
        Task<ServiceResult<bool>> AddExtFile(ExtFile file, CancellationToken ct);
    }

    public class ReportService : IReportService
    {
        

        private readonly PetReporterContext _db;
        private readonly IMatchingQueue _matchingQueue;
        private readonly IExtFileQueue _extFileQueue;
        private readonly IAnimalDescriptionService _animalDescriptionService;

        public ReportService(PetReporterContext db, IMatchingQueue matchingQueue, IExtFileQueue extFileQueue, IAnimalDescriptionService animalDescriptionService)
        {
            _db = db; _matchingQueue = matchingQueue; _extFileQueue = extFileQueue; _animalDescriptionService = animalDescriptionService;
        }

        public async Task<ServiceResult<ReportDto>> AddReport(ReportDto req, CancellationToken ct)
        {
            //Get an instance of reporter user
            var reporterUser = await _db.Users.Where(u => u.UserName == req.UserName).SingleAsync(ct);
            
            //Create a new Report record
            var newReport = new Report { Id = 0, Type = req.Type, AnimalDescriptions = req.AnimalDescriptions, Coordinate = req.Coordinate , UserNavigation = reporterUser };
            _db.Reports.Add(newReport);
            await _db.SaveChangesAsync(ct);

           
            if (newReport != null)
            {
                //Save The Report ExtFiles using a backRound service 
                await _extFileQueue.QueueForExtFileAsync(newReport, req.Base64Files, ct);

                //Start searching for matches reports and link them using a backRound service
                await _matchingQueue.QueueForMatchingAsync(newReport);

                var dto = await _db.Reports
                .Where(r => r.Id == newReport.Id)
                .Select(r => new ReportDto(
                     r.UserNavigation!.UserName,
                     r.Type,
                     r.Coordinate,
                     null!,
                     r.AnimalDescriptions
                 ))
             .SingleAsync(ct);

                return new(dto, ServiceError.None);
            }
            else
            {
                return new(null, ServiceError.NotFound);
            }
            

        }

        public async Task<ServiceResult<bool>> AddExtFile(ExtFile file, CancellationToken ct)
        {
            _db.ExtFiles.Add(file);
            await _db.SaveChangesAsync(ct);
            return new ServiceResult<bool>(true, ServiceError.None);
        }

        




    }
}
