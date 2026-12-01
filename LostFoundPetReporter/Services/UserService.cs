
using LostFoundPetReporter.API.Services.Authentication;
using LostFoundPetReporter.API.Services;
using Microsoft.AspNetCore.Identity;


namespace LostFoundPetReporter.Services
{


    



    public interface IUserService
    {
        Task<ServiceResult<User>> RegisterAsync(User user, string password,CancellationToken ct);
        Task<ServiceResult<User>> LoginAsync(string username, string password, CancellationToken ct);
        Task<ServiceResult<User>> GetUserAsync(string username, CancellationToken ct);
        Task<ServiceResult<User>> UpdateAsync(User user, CancellationToken ct);
        Task<ServiceResult<bool>> DeleteAsync(string username, CancellationToken ct);
        Task<ServiceResult<UserDevice>> RegisterDeviceAsync(UserDevice device, CancellationToken ct);
    }

    public class UserService : IUserService
    {
        private readonly PetReporterContext _db;
        
        private readonly IPasswordHasher<User> _hasher;

        public UserService(PetReporterContext db, IPasswordHasher<User> hasher)
        {
            _db = db;
            _hasher = hasher;
        }



        public async Task<ServiceResult<User>> RegisterAsync(User user, string password, CancellationToken ct)
        {
            //check if user email doesnt exist in db 
            if (await _db.Users.AnyAsync(u => user.Email != null && u.Email == user.Email || user.UserName != null && u.UserName == user.UserName, ct))
                return new(null, ServiceError.Taken);

            //hash password 
            user.HashedPassword = _hasher.HashPassword(user, password);

            //save new user 
            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);

            return new(user, ServiceError.None);   
        }



        public async Task<ServiceResult<User>> LoginAsync(string username , string password, CancellationToken ct)
        {
            //get user entity 
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username, ct);

            if (user is null)
                return new(null, ServiceError.NotFound);

            //verify password hash 
            var verificationResults = _hasher.VerifyHashedPassword(user, user.HashedPassword, password);

            if (verificationResults == PasswordVerificationResult.Failed)
                return new(null, ServiceError.InvalidCredentials);

            return new(user, ServiceError.None);
        }


        public async Task<ServiceResult<User>> GetUserAsync(string username, CancellationToken ct) 
        {    
            User? currentUser = await _db.Users.AsNoTracking()
                                .Where(u => u.UserName == username)
                                .FirstOrDefaultAsync(ct);

            if (currentUser is null)
                return new(null, ServiceError.NotFound);

            return new(currentUser, ServiceError.None);
        }



        public async Task<ServiceResult<User>> UpdateAsync(User user, CancellationToken ct)
        {
            if (await _db.Users.AnyAsync(u => user.Email != null && u.Email == user.Email, ct))
                return new(null, ServiceError.EmailTaken);
            
            //Update only user value that is not null or empty string 
            var rows = await _db.Users.Where(u => u.UserName == user.UserName)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Name, u => !string.IsNullOrEmpty(user.Name) ? user.Name : u.Name)
                    .SetProperty(u => u.Email, u => !string.IsNullOrEmpty(user.Email) ? user.Email : u.Email)
                    .SetProperty(u => u.Phone, u => !string.IsNullOrEmpty(user.Phone) ? user.Phone : u.Phone), ct);

            if (rows == 0)
                return new(null, ServiceError.NotFound);
           
            return new(user, ServiceError.None);
        }


        public async Task<ServiceResult<bool>> DeleteAsync(string username, CancellationToken ct)
        {
            if (!await _db.Users.AnyAsync(u => username != null && u.UserName == username, ct))
                return new(false, ServiceError.NotFound);
            
            var deletedRows = await _db.Users
                .Where(u => u.UserName == username)
                .ExecuteDeleteAsync(ct);

            if (deletedRows == 0)
                return new(false, ServiceError.NotFound);
            
            return new(true, ServiceError.None);
        }



        public async Task<ServiceResult<UserDevice>> RegisterDeviceAsync(UserDevice device, CancellationToken ct)
        {
            var user = device.UserNavigation;
            if (!await _db.Users.AnyAsync(u => user.UserName != null && u.UserName == user.UserName, ct))
                return new(null, ServiceError.NotFound);


            if (await _db.UserDevices.AnyAsync(d => device.Token == d.Token, ct))
                return new(null, ServiceError.Taken);

            _db.UserDevices.Add(device);

            await _db.SaveChangesAsync(ct);

            return new(device, ServiceError.None);
        }


    }
}
