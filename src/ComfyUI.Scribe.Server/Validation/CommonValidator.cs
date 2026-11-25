namespace ComfyUI.Scribe.Server
{
    public class CommonValidator
    {
        public static bool IsIdValid(long id)
        {
            return id > 0;
        }
    }
}
