
using LostFoundPetReporter.CoreDb.Models;
using LostFoundPetReporter.Services;
using LostFoundPetReporter.Services.API;
using LostFoundPetReporter.Services.BackgroundServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics.Metrics;
using System.Security.Claims;
using static LostFoundPetReporter.Services.BackgroundServices.IFileStorageService;





namespace LostFoundPetReporter.Controllers
{
    public record ReportDto(string UserName, ReportType Type, Coordinate? Coordinate, ICollection<string> Base64Files, IDictionary<string, string>? AnimalDescriptions);


    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    //[Authorize]
    public class ReportController : ControllerBase
    {
        
        private readonly IReportService _reports;
        private readonly IUserService _users;
        private readonly IFileStorageService _storageService;
        private readonly IAnimalDescriptionService _animalDescriptionService;
        private string _currentUsername => User.FindFirstValue(ClaimTypes.NameIdentifier)!;


        public ReportController(IReportService reports, IUserService userService, IFileStorageService storageService, IAnimalDescriptionService animalDescriptionService) : base()
        {
            _reports = reports;
            _users = userService;
            _storageService = storageService;
            _animalDescriptionService = animalDescriptionService;
        }


        [ApiVersion("1.0")]
        [HttpPost]
        public async Task<IActionResult> AddReport(ReportDto req, CancellationToken ct)
        {
            if (req.Type != ReportType.Found && req.Type != ReportType.Lost)
                return BadRequest(new ProblemDetails { Title = "Unknown Report Type.", Status = StatusCodes.Status400BadRequest });

            if (string.IsNullOrEmpty(req.UserName))
                return BadRequest(new ProblemDetails { Title = "Report must contain a UserName.", Status = StatusCodes.Status400BadRequest });

            var userRes = await _users.GetUserAsync(req.UserName, ct);

            if (userRes.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "Cannot Send Report, Reporter Username Not Found.", Status = StatusCodes.Status404NotFound });

            //Create instance of a report entity 
            var report = new Report
            {
                Id = 0,
                AnimalDescriptions = req.AnimalDescriptions,
                Coordinate = req.Coordinate,
                Type = req.Type,
                UserNavigation = userRes.Value
            };

            //If request conatin images, save images and convert to ExtFiles Entity 
            if (req.Base64Files != null)
            {
                ICollection<ExtFile> extfiles = [];

                var storedFilesInfo = await Base64stringsToImage(req.Base64Files);
                foreach (var storedFileInfo in storedFilesInfo)
                {
                    var extfile = new ExtFile
                    {
                        Id = 0,
                        ReportNavigation = report,
                        FilePath = storedFileInfo.FilePath,
                        FileName = storedFileInfo.FileName,
                        Description = storedFileInfo.FileType
                    };

                    extfiles.Add(extfile);
                }

                report.ExtFilesNavigation = extfiles;
            }

             
            var AddRes = await _reports.AddReport(report,ct);

            if (AddRes.Error == ServiceError.Unknown)
                return Problem( "Internal Error, could not save report." ); 

            return Ok(new { Message = "Report has been added successfully." ,Status = StatusCodes.Status201Created});
        }



        [ApiVersion("1.0")]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReportDto>>> GetReports(int? ReportId, string? Username, bool? FullMetadata, CancellationToken ct)
        {
            var reportsRes = await _reports.GetReports(ReportId, Username, FullMetadata, ct);

            if (reportsRes.Error == ServiceError.Unknown)
                return Problem("Internal Error.");

            var reports = reportsRes.Value;

            var dto = reports!
                .Select(r => new ReportDto(
                     r.UserNavigation!.UserName,
                     r.Type,
                     r.Coordinate,
                     null!,
                     r.AnimalDescriptions
                 ));

            return Ok(dto);
        }

        [ApiVersion("1.0")]
        [HttpDelete]
        public async Task<ActionResult<string>> DeleteReport(int? ReportId, string? Username, ReportType Type, CancellationToken ct)
        {
            //Admin can delete every report
            // User can only delete his own report
            if (_currentUsername != Username && _currentUsername != "Admin") return Forbid();

            if (Type != ReportType.Found && Type != ReportType.Lost)
                return BadRequest(new ProblemDetails { Title = "Unknown Report Type.", Status = StatusCodes.Status400BadRequest });

            if (!ReportId.HasValue)
                return BadRequest(new ProblemDetails { Title = "Must Include ReportId.", Status = StatusCodes.Status400BadRequest });

            var reportsRes = await _reports.DeleteReports(ReportId.Value, Username!, Type ,ct);

            if (reportsRes.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "Report Not Found.", Status = StatusCodes.Status404NotFound });

            if (reportsRes.Error == ServiceError.Unknown)
                return Problem("Internal Error.");

            var recordsDeleted = reportsRes.Value;

            return Ok($"succsesfuly deleted {recordsDeleted} reports");
        }



        [ApiVersion("1.0")]
        [HttpPost("ImageToAnimalDescription")]
        public async Task<ActionResult<IDictionary<string, string>>> ImageToAnimalDescription(ICollection<string> Base64Files , CancellationToken ct)
        {
            if (Base64Files == null || Base64Files.Count == 0)
            {
                return BadRequest("At least one image is required.");
            }

            var animalDescriptionRes = await _animalDescriptionService.ImageToAnimalDescriptionAsync(Base64Files, ct);

            if (animalDescriptionRes.Error == ServiceError.AI_Error)
                return Problem("Image AI reader is unavilable.");

            if (animalDescriptionRes.Error == ServiceError.Unknown)   
                return Problem("Internal Error.");

            return Ok(animalDescriptionRes.Value);
        }




        private async Task<ICollection<StoredFileInfo>> Base64stringsToImage (ICollection<string> Base64Files)
        {
            string[] base64FilesArr = Base64Files.ToArray();
            ICollection<StoredFileInfo> StoredFilesInfo = [];

            int counter = 1;
            foreach (string fileStr in base64FilesArr)
            {
                string fileName = $"report{DateTime.Now:ddMMyyHHmmss}_{counter}.jpg";
                StoredFileInfo storedFileInfo = await _storageService.SaveBase64Async(fileStr, fileName);

                counter++;
                StoredFilesInfo.Add(storedFileInfo);
            }

            return StoredFilesInfo;
        }
    }
}