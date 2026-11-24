
using LostFoundPetReporter.API.Services.Authentication;
using LostFoundPetReporter.API.Services;
using Microsoft.AspNetCore.Identity;


namespace LostFoundPetReporter.Services
{


    public record UserDto(string UserName, string? Name, string? LastName, string? Email, string? Phone, string? Password);
    public record DeviceDto(string Token, DevicePlatform Platform, DateTime LastUpdated);



    public interface IUserService
    {
        Task<ServiceResult<UserDto>> RegisterAsync(UserDto req, CancellationToken ct);
        Task<ServiceResult<string>> LoginAsync(UserDto req, CancellationToken ct);
        Task<ServiceResult<UserDto>> GetCurrentUserAsync(string username, CancellationToken ct);
        Task<ServiceResult<UserDto>> UpdateAsync(string username, UserDto req, CancellationToken ct);
        Task<ServiceResult<DeviceDto>> RegisterDeviceAsync(string username, DeviceDto req, CancellationToken ct);
    }

    public class UserService : IUserService
    {
        private readonly PetReporterContext _db;
        private readonly IJwtService _jwtService;
        private readonly IPasswordHasher<User> _hasher;

        public UserService(PetReporterContext db, IJwtService jwtService, IPasswordHasher<User> hasher)
        {
            _db = db; _jwtService = jwtService; _hasher = hasher;
        }



        public async Task<ServiceResult<UserDto>> RegisterAsync(UserDto req, CancellationToken ct)
        {

            if (await _db.Users.AnyAsync(u => req.Email != null && u.Email == req.Email, ct))
            {
                return new(null, ServiceError.EmailTaken);
            }

            var user = new User { UserName = req.UserName, Name = req.Name, LastName = req.LastName, HashedPassword = "", Email = req.Email, Phone = req.Phone };
            user.HashedPassword = _hasher.HashPassword(user, req.Password!);

            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);

            var userDto = await _db.Users
             .Where(u => u.UserName == req.UserName)
             .Select(u => new UserDto(
                 u.UserName,
                 u.Name,
                 u.LastName,
                 u.Email,
                 u.Phone,
                 null))
             .SingleAsync(ct);

            return new(userDto,ServiceError.None);

            
        }

        public async Task<ServiceResult<string>> LoginAsync(UserDto req, CancellationToken ct)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == req.UserName, ct);

            if (user is null)
                return new(null, ServiceError.NotFound);

            var verificationResults = _hasher.VerifyHashedPassword(user, user.HashedPassword, req.Password!);


            if (verificationResults == PasswordVerificationResult.Failed)
                return new(null, ServiceError.InvalidCredentials);

            return new(_jwtService.CreateToken(user.UserName, out var expiresAt));  
        }

        public async Task<ServiceResult<UserDto>> GetCurrentUserAsync(string username, CancellationToken ct) { 
      
            User? currentUser = await _db.Users.AsNoTracking()
                                .Where(u => u.UserName == username)
                                .FirstOrDefaultAsync(ct);

            if (currentUser is null)
                return new(null, ServiceError.NotFound);

            var userDto = await _db.Users
             .Where(u => u.UserName == username)
             .Select(u => new UserDto(
                 u.UserName,
                 u.Name,
                 u.LastName,
                 u.Email,
                 u.Phone,
                 null))
             .SingleAsync(ct);

            return new(userDto, ServiceError.None);
        }

        public async Task<ServiceResult<UserDto>> UpdateAsync(string username, UserDto req, CancellationToken ct)
        {

            if (await _db.Users.AnyAsync(u => req.Email != null && u.Email == req.Email, ct))
            {
                return new(null, ServiceError.EmailTaken);
            }


            var rows = await _db.Users.Where(u => u.UserName == username)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Name, u => !string.IsNullOrEmpty(req.Name) ? req.Name : u.Name)
                    .SetProperty(u => u.Email, u => !string.IsNullOrEmpty(req.Email) ? req.Email : u.Email)
                    .SetProperty(u => u.Phone, u => !string.IsNullOrEmpty(req.Phone) ? req.Phone : u.Phone), ct);

            if (rows == 0)
            {
                return new(null, ServiceError.NotFound);
            }

            var userDto = await _db.Users
             .Where(u => u.UserName == username)
             .Select(u => new UserDto(
                 u.UserName,
                 u.Name,
                 u.LastName,
                 u.Email,
                 u.Phone,
                 null))
             .SingleAsync(ct);

            return new(userDto, ServiceError.None);


        }


        public async Task<ServiceResult<DeviceDto>> RegisterDeviceAsync(string username, DeviceDto req, CancellationToken ct)
        {
            var currentuser = _db.Users.FirstOrDefault(u => u.UserName == username);

            if (currentuser == null)
                return new(null, ServiceError.NotFound);

            var userDevice = new UserDevice {Id = 0, UserNavigation = currentuser, Token = req.Token,Platform = DevicePlatform.Android };
            _db.UserDevices.Add(userDevice);

            await _db.SaveChangesAsync(ct);

            var deviceDto = await _db.UserDevices
             .Where(d => d.Token == req.Token)
             .Select(d => new DeviceDto(
                 d.Token,
                 d.Platform,
                 d.LastUpdated))
             .SingleAsync(ct);

            return new(deviceDto, ServiceError.None);
        }


    }
}
