namespace Scribe.Server
{
    public static class ExceptionExtensions
    {
        public static JsonError ToJsonError(this Exception ex)
        {
            if (ex is ServerException se)
            {
                return new JsonError(se.Code, ex.Message);
            }

            return new JsonError(ErrorCode.Unknown, ex.Message);
        }

        public static JsonError ToJsonError(this ServerException ex)
        {
            return new JsonError(ex.Code, ex.Message);
        }
    }
}
