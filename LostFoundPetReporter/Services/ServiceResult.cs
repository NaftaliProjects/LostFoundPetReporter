using LostFoundPetReporter.Services.UserService;
using System.Diagnostics.Tracing;

namespace LostFoundPetReporter.Services
{
    public enum ServiceError { None, EmailTaken, NotFound, InvalidCredentials }
    public record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None)
    {
        public bool Succeeded => Error == ServiceError.None;
    }
}
