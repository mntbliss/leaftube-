using System.Net;

namespace leaftube.Core.Catalog;

// YouTube refused a request. Keeps what was asked and what came back, for the report on the error page.
internal sealed class CatalogRequestException(string request, string response, HttpStatusCode status, bool isSignedIn)
    : HttpRequestException($"{request} failed with {(int)status}, signed in: {isSignedIn}", null, status)
{
    public string Request { get; } = request;
    public string Response { get; } = response;
}
