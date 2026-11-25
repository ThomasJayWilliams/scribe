using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ComfyUI.Scribe.Server
{
    public sealed class GlobalExceptionFilter : IExceptionFilter
    {
        public void OnException(ExceptionContext context)
        {
            if (context.Exception is ServerException ex)
            {
                context.Result = new ObjectResult(new[] { ex.ToJsonError() });
                context.HttpContext.Response.StatusCode = ex.StatusCode;
                context.ExceptionHandled = true;
            }

            else if (context.Exception is ValidationException ve)
            {
                context.Result = new ObjectResult(ve.ToJsonErrors());
                context.HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                context.ExceptionHandled = true;
            }
        }
    }
}