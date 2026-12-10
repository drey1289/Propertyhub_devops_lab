using Microsoft.AspNetCore.Mvc;
using PropertyHub.Contracts;
using PropertyHub.Web.Models;
using PropertyHub.Web.Services;

namespace PropertyHub.Web.Controllers;

public sealed class HomeController(PropertyHubClient api) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var groups = await Task.WhenAll(
            Group(ListingSection.Buy, "Homes for sale", ct),
            Group(ListingSection.Rent, "Homes to rent", ct),
            Group(ListingSection.Archive, "Recently sold & rented", ct));
        return View(new HomePage(groups));
    }

    [Route("/error/{statusCode:int?}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error(int? statusCode)
    {
        var status = statusCode ?? StatusCodes.Status500InternalServerError;
        Response.StatusCode = status;
        return View("~/Views/Shared/Error.cshtml", status);
    }

    private async Task<ListingGroup> Group(ListingSection section, string title, CancellationToken ct)
    {
        var query = PropertyHubClient.Query(new() { Section = section, PageSize = 3 });
        return new(section, title, await api.GetAsync<PropertyPage>("api/properties" + query, ct));
    }
}
