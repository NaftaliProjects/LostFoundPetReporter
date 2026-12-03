
using LostFoundPetReporter.Services.Notification;
using LostFoundPetReporter.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Collections;


namespace LostFoundPetReporter.Services.BackgroundServices
{
    public class MatchResult
    {
        public double Score { get; set; }

        public string MatchReason { get; set; } = "";
    }

    public interface IMatchingService
    {
        Task TryMatchReportAsync(Report report, CancellationToken cancellationToken = default);
    }
    public class MatchingService : IMatchingService
    {
        private readonly PetReporterContext _db;
        private readonly IPushNotificationService _pushNotificationService;

        private const double MinimumMatchScore = 0.70;

        public MatchingService(PetReporterContext db, IPushNotificationService pushNotificationService)
        {
            _db = db;
            _pushNotificationService = pushNotificationService;
        }

        // Direction 1: One FoundReport against many LostReports
        public async Task TryMatchReportAsync(Report report, CancellationToken cancellationToken = default)
        {
            if (report == null)
                return;

            cancellationToken.ThrowIfCancellationRequested();

            var fromDate = report.DateReported.AddDays(-1);
            var toDate = report.DateReported.AddMonths(3);


            var candidateReports =  _db.Reports.Where(r => r.Type != report.Type && r.DateReported >= fromDate && r.DateReported <= toDate).ToArray();
            
            if (!candidateReports.Any())
                return;

            ICollection<ICollection<UserDevice>> userDevices = [];

            bool isMatch = false;
            foreach (Report candidateReport in candidateReports)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = CalculateMatchScore(candidateReport, report);

                if (result.Score < MinimumMatchScore)
                    continue;

                Report? LostReportNavigation = null;
                Report? FoundReportNavigation = null;

                if (report.Type == ReportType.Lost)
                {
                    LostReportNavigation = report;
                    FoundReportNavigation = candidateReport;
                }
                else
                {
                    LostReportNavigation = candidateReport;
                    FoundReportNavigation = report;
                }

                LostFoundMatch match = new LostFoundMatch
                {
                    Id = 0,
                    Score = result.Score,
                    MatchReason = result.MatchReason,
                    LostReportNavigation = LostReportNavigation,
                    FoundReportNavigation = FoundReportNavigation
                };
                
                report.MatchesReports.Add(match);
                
                userDevices.Add(candidateReport.UserNavigation!.Devices!);

                isMatch = true;
            }

            if (isMatch)
            {
                _db.Reports.Update(report);
                _db.SaveChanges();

                if (report.Type == ReportType.Lost && report.UserNavigation?.Devices is { Count: > 0 })
                    userDevices = [report.UserNavigation.Devices];
                await _pushNotificationService.SendMatchNotificationAsync(userDevices, cancellationToken);



            }
        }


       
      
        
        private MatchResult CalculateMatchScore(Report found, Report lost)
        {
            //Normalize Both Description
            IDictionary<string, string> foundDescriptions = found.AnimalDescriptions!
                .ToDictionary(
                    x => x.Key.ToLowerInvariant(),
                    x => x.Value.ToLowerInvariant()
                );

            IDictionary<string, string> lostDescriptions = lost.AnimalDescriptions!
                .ToDictionary(
                    x => x.Key.ToLowerInvariant(),
                    x => x.Value.ToLowerInvariant()
                );


            //set weights
            double totalWeight = 0;
            double earnedWeight = 0;
            var reasons = new List<string>();

            foreach (var foundDescription in foundDescriptions)
            {

                //find two keys that are the same and compare them
                string foundDescVal = foundDescription.Value;
                string foundDescKey = foundDescription.Key;
                if (lostDescriptions.TryGetValue(foundDescKey, out string? lostDescVal))
                {
                    // Type is a strong constraint.
                    if (foundDescKey.Equals("type") && !Equals(lostDescVal, foundDescVal))
                        return new MatchResult { Score = 0, MatchReason = "Animal types do not match." };

                    if(foundDescKey.Equals("breed"))
                        AddScore(ref earnedWeight, ref totalWeight, 0.15, CompareText(lostDescVal, foundDescVal));

                    if (foundDescKey.Equals("colors"))
                        AddScore(ref earnedWeight, ref totalWeight, 0.15, CompareColors(lostDescVal, foundDescVal));

                    //Customize Data -> simply compare text with low Weight
                    AddScore(ref earnedWeight, ref totalWeight, 0.1, CompareText(lostDescVal, foundDescVal));

                    reasons.Add($"Same {foundDescKey}");

                }

            }


            AddScore(ref earnedWeight, ref totalWeight, 0.07, CompareDistance(found, lost));
         

            var score = totalWeight == 0
            ? 0
            : earnedWeight / totalWeight;

            return new MatchResult
            {
                Score = score,
                MatchReason = string.Join(". ", reasons) + "."
            };

        }

        

        private static double? GetDistanceKm(Report found, Report lost)
        {
            var foundCoordinate = found.Coordinate;


            var lostCoordinate = lost.Coordinate;
               

            if (foundCoordinate == null || lostCoordinate == null)
            {
                return null;
            }

            return CalculateDistanceKm(
                lostCoordinate.Latitude,
                lostCoordinate.Longitude,
                foundCoordinate.Latitude,
                foundCoordinate.Longitude);
        }

        private static double CompareAge(double? first, double? second)
        {
            if (!first.HasValue || !second.HasValue)
                return -1;

            var difference = Math.Abs(first.Value - second.Value);

            return difference switch
            {
                0 => 1.0,
                <= 1 => 0.8,
                <= 2 => 0.5,
                <= 4 => 0.2,
                _ => 0.0
            };
        }

        private static HashSet<string> ParseValues(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new HashSet<string>();

            return value
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToHashSet();
        }





        private static void AddScore(ref double earnedWeight, ref double totalWeight, double weight, double similarity)
        {
            if (similarity < 0)
                return;

            totalWeight += weight;
            earnedWeight += weight * similarity;
        }


        private static double CompareText(string? first, string? second)
        {
            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
                return -1;

            return string.Equals(first, second) ? 1.0 : 0.0;
      
        }



        private static double CompareColors(string? first, string? second)
        {
            var firstColors = ParseValues(first);
            var secondColors = ParseValues(second);

            if (firstColors.Count == 0 || secondColors.Count == 0)
                return -1;

            var intersection = firstColors.Intersect(secondColors).Count();

            if (intersection == 0)
                return 0;

            var union = firstColors.Union(secondColors).Count();

            return (double)intersection / union;
        }


        private static double CompareDistance(Report found, Report lost)
        {
            var foundCoordinate = found.Coordinate;
               

            var lostCoordinate = lost.Coordinate;

            if (foundCoordinate == null || lostCoordinate == null)
            {
                return -1;
            }

            var distanceKm = CalculateDistanceKm(
                lostCoordinate.Latitude,
                lostCoordinate.Longitude,
                foundCoordinate.Latitude,
                foundCoordinate.Longitude);

            return distanceKm switch
            {
                <= 1 => 1.0,
                <= 3 => 0.9,
                <= 5 => 0.75,
                <= 10 => 0.5,
                <= 20 => 0.25,
                _ => 0.0
            };
        }


        private static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double earthRadiusKm = 6371;

            var dLat = DegreesToRadians(lat2 - lat1);
            var dLon = DegreesToRadians(lon2 - lon1);

            var a =
                Math.Sin(dLat / 2) *
                Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians(lat1)) *
                Math.Cos(DegreesToRadians(lat2)) *
                Math.Sin(dLon / 2) *
                Math.Sin(dLon / 2);

            var c = 2 * Math.Atan2(
                Math.Sqrt(a),
                Math.Sqrt(1 - a));

            return earthRadiusKm * c;
        }

        private static double DegreesToRadians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }

    }
}

    
        
    

