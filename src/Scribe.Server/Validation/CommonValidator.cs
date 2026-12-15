namespace Scribe.Server
{
    public static class CommonValidator
    {
        public static bool IsIdValid(long id)
        {
            return id > 0;
        }
    }
}
