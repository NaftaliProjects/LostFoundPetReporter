
using LostFoundPetReporter.API.Services.API;
using LostFoundPetReporter.API.Services.BackgroundServices;
using LostFoundPetReporter.CoreDb.Models;
using LostFoundPetReporter.Services;





namespace LostFoundPetReporter.API.Controllers
{
    public class ReportController : ControllerBase
    {
        
        private readonly IReportService _reports;

       
        public ReportController(IReportService reports, IMatchingQueue matchingQueue, IExtFileQueue extFileQueue , IAnimalDescriptionService animalDescriptionService) : base(repo)
        {
            _extFileQueue = extFileQueue;
            _matchingQueue = matchingQueue;
            _animalDescriptionService = animalDescriptionService;
            _reports = reports;
        }


        [ApiVersion("1.0")]
        [HttpPost]
        public async Task<ActionResult<ReportResponse>> AddFoundReport(ReportRequest req, CancellationToken ct)
        {
            var AddResult = _reports.AddReport(req);

            if (AddResult.Succeed)
            {
                _matchingQueue.QueueForMatchingAsync(AddResult.Value);
                _extFileQueue.QueueForExtFileAsync(AddResult.Value);
                return Ok(new { Message = "Report has been added successfully." });
            }
            else
            {
                return 
            }

            
        }


        /// <summary>
        /// Gets all FoundReport records for a user.
        /// </summary>
        /// <param name="id">Primary key of the User</param>
        /// <returns>All FoundReports for a user</returns>
        [ApiVersion("1.0")]
        [HttpGet("ByUser/{id}")]
        public ActionResult<IEnumerable<ReportDto>> GetFoundReportsByUserId(int? id)
        {
            if (id.HasValue && id.Value > 0)
            {
                var entities = ((IFoundReportRepo)_mainRepo).GetAllByUserId(id.Value);
                var dtos = entities.Select(ReportDto.FromEntity);
                return Ok(dtos);
            }

            return NoContent();
        }


        [ApiVersion("1.0")]
        [HttpPost("ImageToAnimalDescription")]
        public async Task<ActionResult<AnimalDescriptionDto>> ImageToAnimalDescription([FromBody] ImageToAnimalDescriptionDto dto, CancellationToken cancellationToken)
        {
            if (dto.PictureBase64List == null || dto.PictureBase64List.Count == 0)
            {
                return BadRequest("At least one image is required.");
            }

            var animalDescription = await _animalDescriptionService.ImageToAnimalDescriptionAsync(dto.PictureBase64List, cancellationToken);


            return Ok(animalDescription);
        }
    }
}