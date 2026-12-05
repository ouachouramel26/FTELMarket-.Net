using FTELMarket.Services;
using Microsoft.AspNetCore.Mvc;

namespace FTELMarket.Controllers;

[ApiController]
[Route("api/sync")]
public class SyncController(FlakyService flakyService) : ControllerBase
{
    [HttpPost("customers")]
    public async Task<ActionResult<SyncReport>> SyncCustomers(CancellationToken ct)
    {
        var report = await flakyService.SyncCustomersAsync(ct);
        return Ok(report);
    }

    [HttpPost("products")]
    public async Task<ActionResult<SyncReport>> SyncProducts(CancellationToken ct)
    {
        var report = await flakyService.SyncProductsAsync(ct);
        return Ok(report);
    }

    [HttpPost("orders")]
    public async Task<ActionResult<SyncReport>> SyncOrders(CancellationToken ct)
    {
        var report = await flakyService.SyncOrdersAsync(ct);
        return Ok(report);
    }

    [HttpPost("all")]
    public async Task<ActionResult<object>> SyncAll(CancellationToken ct)
    {
        var customers = await flakyService.SyncCustomersAsync(ct);
        var products = await flakyService.SyncProductsAsync(ct);
        var orders = await flakyService.SyncOrdersAsync(ct);

        return Ok(new { customers, products, orders });
    }
}