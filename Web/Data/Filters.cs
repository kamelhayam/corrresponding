using Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Web.Filters;

public class BusinessRuleExceptionFilter : IExceptionFilter
{
    private readonly ITempDataDictionaryFactory _tempDataFactory;
    private readonly ILogger<BusinessRuleExceptionFilter> _logger;

    public BusinessRuleExceptionFilter(
        ITempDataDictionaryFactory tempDataFactory,
        ILogger<BusinessRuleExceptionFilter> logger)
    {
        _tempDataFactory = tempDataFactory;
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not BusinessRuleException ex)
            return;

        _logger.LogWarning("Business rule rejected a request: {Message}", ex.Message);

        var tempData = _tempDataFactory.GetTempData(context.HttpContext);
        tempData["ErrorMessage"] = ex.Message;

        var target = "/Correspondence";
        var referer = context.HttpContext.Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Authority, context.HttpContext.Request.Host.Value, StringComparison.OrdinalIgnoreCase))
        {
            target = uri.PathAndQuery;
        }

        context.Result = new RedirectResult(target);
        context.ExceptionHandled = true;
    }
}