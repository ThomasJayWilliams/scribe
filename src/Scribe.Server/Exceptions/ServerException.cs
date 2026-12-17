namespace Scribe.Server
{
    public class ServerException : Exception
    {
        public ErrorCode? Code { get; init; }
        public int StatusCode { get; init; }

        public ServerException(ErrorCode? code,
            string? message,
            int? statusCode = default,
            Exception? innerException = null) : base(message, innerException)
        {
            Code = code;
            StatusCode = statusCode ?? StatusCodes.Status500InternalServerError;
        }
    }
}
