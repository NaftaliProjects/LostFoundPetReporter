

using LostFoundPetReporter.Services.API;
using LostFoundPetReporter.Services.BackgroundServices;




namespace LostFoundPetReporter.Services
{

    public interface IReportService
    {
        Task<ServiceResult<Report>> AddReport(Report report, CancellationToken ct);
        Task<ServiceResult<bool>> AddExtFile(ExtFile file, CancellationToken ct);
        Task<ServiceResult<Report[]>> GetReports(int? ReportId, string? Username,bool? FullMetadata, CancellationToken ct);
        Task<ServiceResult<int?>> DeleteReports(int ReportId, string Username, ReportType ReportType, CancellationToken ct);
    }
    //1116197
    //
    public class ReportService : IReportService
    {
        private readonly PetReporterContext _db;
        private readonly IMatchingQueue _matchingQueue;
        private readonly IAnimalDescriptionService _animalDescriptionService;

        public ReportService(PetReporterContext db, IMatchingQueue matchingQueue,  IAnimalDescriptionService animalDescriptionService)
        {
            _db = db; _matchingQueue = matchingQueue; 
            _animalDescriptionService = animalDescriptionService;
        }


        
       

        public async Task<ServiceResult<Report>> AddReport(Report report, CancellationToken ct)
        {
            try
            {
                
                _db.Reports.Add(report);
                await _db.SaveChangesAsync(ct);

                //Start searching for matches reports and link them using a backRound service
                await _matchingQueue.QueueForMatchingAsync(report);

                return new(report, ServiceError.None);
            }
            catch
            {
                return new(null, ServiceError.Unknown);
            }
        }

        public async Task<ServiceResult<int?>> DeleteReports(int ReportId, string Username, ReportType ReportType,  CancellationToken ct)
        {
            try
            {
                var reportToDelete = await _db.Reports
                    .Include(r => r.UserNavigation)
                    .FirstOrDefaultAsync(r => r.Id == ReportId, ct);

                if (reportToDelete == null)
                    return new(null, ServiceError.NotFound);

                if (reportToDelete.UserNavigation != null && reportToDelete.UserNavigation.UserName != Username)
                    return new(null, ServiceError.InvalidCredentials);

                await using var tx = await _db.Database.BeginTransactionAsync(ct);


                if (ReportType == ReportType.Lost)
                {
                    await _db.LostFoundMatches
                        .Where(m => m.LostReportNavigation.Id == ReportId)
                        .ExecuteDeleteAsync(ct);
                }


                var deletedRecordsNum = await _db.Reports
                    .Where(r => r.Id == ReportId)
                    .ExecuteDeleteAsync(ct);

                await tx.CommitAsync(ct);

                return new(deletedRecordsNum, ServiceError.None);
            }
            catch
            {
                return new(null, ServiceError.Unknown);
            }
        }


        public async Task<ServiceResult<Report[]>> GetReports(int? ReportId, string? Username, bool? FullMetadata ,CancellationToken ct)
        {
            try
            {
                var query = _db.Reports.AsQueryable();

                if (ReportId.HasValue)
                    query = query.Where(r => r.Id == ReportId.Value);

                if (!string.IsNullOrEmpty(Username))
                    query = query.Where(r => r.UserNavigation != null && r.UserNavigation.UserName == Username);

                query = query.Include(r => r.MatchesReports).ThenInclude(m => m.FoundReportNavigation);
                query = query.Include(r => r.UserNavigation);

                var reports = query.ToArray();

                return new(reports, ServiceError.None);
            }
            catch
            {
                return new(null, ServiceError.Unknown);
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
