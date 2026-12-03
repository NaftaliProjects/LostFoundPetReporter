using FirebaseAdmin.Messaging;
using LostFoundPetReporter.Services.Authentication;
using LostFoundPetReporter.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using System.Security.Claims;




namespace LostFoundPetReporter.API.Controllers
{
    
    public record UserDto(string UserName, string? Name, string? LastName, string? Email, string? Phone, string? Password);
    public record DeviceDto(string Token, DevicePlatform Platform, DateTime LastUpdated);

    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    //[Authorize]
    public class UserController : ControllerBase
    {
        private IJwtService _jwtService;
        private readonly IUserService _users;
        private string _currentUsername => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public UserController(IUserService users, IJwtService jwtService)
        {
            _users = users;
            _jwtService = jwtService;
        } 

        

        [AllowAnonymous]
        [HttpPost("register")]
        public async Task<ActionResult<UserDto>> Register(UserDto req, CancellationToken ct)
        {
            //register request must contain username , email and password. 
            if ( string.IsNullOrEmpty(req.Password) || string.IsNullOrEmpty(req.UserName) || string.IsNullOrEmpty(req.Email))
                return BadRequest(new ProblemDetails { Title = "Register must contain username , email and password. .", Status = StatusCodes.Status400BadRequest });

            var user = new User
            {
                UserName = req.UserName,
                Name = req.Name,
                LastName = req.LastName,
                HashedPassword = null!,
                Email = req.Email,
                Phone = req.Phone
            };

            //Register User 
            var newUserResult = await _users.RegisterAsync(user, req.Password, ct);                

            if (newUserResult.Error == ServiceError.Taken)
                return Conflict(new ProblemDetails { Title = "Email or Username already exist" });

            var userDto = new UserDto(
                req.UserName,
                req.Name,
                req.LastName,
                req.Email,
                req.Phone,
                null
            );


            return CreatedAtAction(nameof(GetCurrentUser), newUserResult.Value);

        }


        [HttpPost("login"), AllowAnonymous]
        public async Task<IActionResult> Login(UserDto req, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(req.Password) || string.IsNullOrEmpty(req.UserName))
                return BadRequest("Password and UserName is required.");

            var result = await _users.LoginAsync(req.UserName, req.Password, ct);

            if (result.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "User not found", Status = StatusCodes.Status404NotFound });

            if (result.Error == ServiceError.InvalidCredentials)
                return Unauthorized(new ProblemDetails { Title = "Invalid credentials", Status = StatusCodes.Status401Unauthorized });


            User user = result.Value!;
            if (user != null)
            {
                string newToken = _jwtService.CreateToken(user.UserName, out var expiresAt);
                return Ok(new { token = newToken });
            }
            else
                return Problem(
                            title: "Authentication error",
                            detail: "Login succeeded without returning a user record.",
                            statusCode: StatusCodes.Status500InternalServerError
                            );

        }

        [HttpGet("CurrentUser")]
        public async Task<ActionResult<UserDto>> GetCurrentUser(CancellationToken ct)
        {
            var currentUserResult = await _users.GetUserAsync(_currentUsername, ct);

            if (currentUserResult.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "User not found", Status = StatusCodes.Status404NotFound });

            User currentUser = currentUserResult.Value!;

            var userDto = new UserDto(
                 currentUser.UserName,
                 currentUser.Name,
                 currentUser.LastName,
                 currentUser.Email,
                 currentUser.Phone,
                 null
                 );

            return Ok(currentUserResult.Value);
        }




        [HttpPut("UpdateUser")]
        public async Task<IActionResult> UpdateUser(UserDto req, CancellationToken ct)
        {
            //Admin can edit every user
            // User can only edit his own profile
            if (_currentUsername != _currentUsername && _currentUsername != "Admin") return Forbid();

            var user = new User
            {
                UserName = req.UserName,
                Name = req.Name,
                LastName = req.LastName,
                HashedPassword = null!,
                Email = req.Email,
                Phone = req.Phone
            };

            var result = await _users.UpdateAsync(user, ct);

            if (result.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "User not found", Status = StatusCodes.Status404NotFound });

            if (result.Error == ServiceError.EmailTaken)
                return Conflict(new ProblemDetails { Title = "Email already registered", Status = StatusCodes.Status409Conflict });

            return Ok(req);
        }



        [ApiVersion("1.0")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(string username, CancellationToken ct)
        {
            //Admin can edit every user
            // User can only edit his own profile
            if (_currentUsername != _currentUsername && _currentUsername != "Admin") return Forbid();

            var result = await _users.DeleteAsync(username,ct);

            if (result.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "User not found", Status = StatusCodes.Status404NotFound });

            return Ok(new { Message = "User deleted successfully." });
        }


   
        [ApiVersion("1.0")]
        [Authorize]
        [HttpPost("RegisterDevice")]
        public async Task<IActionResult> RegisterDevice(DeviceDto req, CancellationToken ct)
        {

            if (string.IsNullOrEmpty(req.Token))
            {
                return BadRequest(new ProblemDetails { Title = "FCM token is required", Status = StatusCodes.Status400BadRequest });
            }

            if (string.IsNullOrEmpty(req.Platform.ToString()))
            {
                return BadRequest(new ProblemDetails { Title = "Platform is required", Status = StatusCodes.Status400BadRequest });
            }

            if (_currentUsername == null)
            {
                return Unauthorized();
            }

            var getUserRes = await _users.GetUserAsync(_currentUsername, ct);
            if (getUserRes.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "cannot register device because User not found", Status = StatusCodes.Status404NotFound });

            var user = getUserRes.Value;

            UserDevice device = new UserDevice { Id = 0, Token = req.Token, Platform = req.Platform , UserNavigation = user! };


            var result = await _users.RegisterDeviceAsync(device, ct);
                

            if (result.Error == ServiceError.NotFound)
                return NotFound(new ProblemDetails { Title = "cannot register device because User not found", Status = StatusCodes.Status404NotFound });
            if (result.Error == ServiceError.Taken)
                return Conflict(new ProblemDetails { Title = "cannot register device because Device Token already in use", Status = StatusCodes.Status404NotFound });

            return Ok(new { Message = "Device token registered successfully." });

        }


    }
}
