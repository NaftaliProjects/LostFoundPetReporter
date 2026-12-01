
using System.Diagnostics.Tracing;

namespace LostFoundPetReporter.Services
{
    public enum ServiceError { None, Taken, EmailTaken, NotFound, InvalidCredentials, Unknown , AI_Error }
    public record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None)
    {
        public bool Succeeded => Error == ServiceError.None;
    }
}
