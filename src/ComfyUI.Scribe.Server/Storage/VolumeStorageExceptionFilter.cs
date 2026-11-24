using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ComfyUI.Scribe.Server.Storage;

public sealed class VolumeStorageExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not VolumeStorageException exception)
            return;

        context.Result = new ObjectResult(new { error = exception.Message })
        {
            StatusCode = exception.StatusCode
        };
        context.ExceptionHandled = true;
    }
}
