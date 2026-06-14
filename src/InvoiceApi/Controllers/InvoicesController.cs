using InvoiceApi.Models;
using InvoiceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InvoiceApi.Controllers;

[ApiController]
[Route("api/invoices")]
[Authorize]
[Produces("application/json")]
public class InvoicesController(InvoiceService invoices, ILogger<InvoicesController> log) : ControllerBase
{
    /// <summary>Create a new invoice. Starts in Draft status.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(InvoiceDetail), 201)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest req)
    {
        var invoice = await invoices.CreateAsync(req);
        return CreatedAtAction(nameof(Get), new { id = invoice.Id }, invoice);
    }

    /// <summary>List invoices with filtering and pagination.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<InvoiceSummary>), 200)]
    public async Task<IActionResult> List([FromQuery] ListInvoicesRequest req)
    {
        var result = await invoices.ListAsync(req);
        return Ok(result);
    }

    /// <summary>Get full invoice detail including line items.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(InvoiceDetail), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Get(Guid id)
    {
        var invoice = await invoices.GetAsync(id);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    /// <summary>
    /// Move an invoice to a new status.
    /// The response includes which transitions are valid from the new state.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(InvoiceDetail), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest req)
    {
        try
        {
            var updated = await invoices.UpdateStatusAsync(id, req);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            // Status transition was invalid - this is a business rule violation, not a bug
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Dashboard summary: revenue, outstanding, overdue, breakdown by status.</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(DashboardStats), 200)]
    public async Task<IActionResult> Dashboard()
    {
        var stats = await invoices.GetDashboardAsync();
        return Ok(stats);
    }
}
