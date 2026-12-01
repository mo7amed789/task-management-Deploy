using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Task_Management_API.Dtos.RecurringTasks;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers;

[Route("[controller]")]
[ApiController, Authorize]
public sealed class RecurringTaskController : ControllerBase
{
    private readonly IRecurringTaskService _service;
    public RecurringTaskController(IRecurringTaskService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<RecurringTaskResponseDto>>> GetAll() => Ok(await _service.GetAllAsync(UserId(), User.IsInRole("Admin")));
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RecurringTaskResponseDto>> Get(int id) => (await _service.GetByIdAsync(id, UserId(), User.IsInRole("Admin"))) is { } item ? Ok(item) : NotFound();
    [HttpPost]
    public async Task<ActionResult<RecurringTaskResponseDto>> Create(CreateRecurringTaskDto dto)
    {
        var item = await _service.CreateAsync(dto, UserId()!.Value);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }
    [HttpPut("{id:int}")]
    public async Task<ActionResult<RecurringTaskResponseDto>> Update(int id, UpdateRecurringTaskDto dto) => (await _service.UpdateAsync(id, dto, UserId(), User.IsInRole("Admin"))) is { } item ? Ok(item) : NotFound();
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) => await _service.DeleteAsync(id, UserId(), User.IsInRole("Admin")) ? NoContent() : NotFound();
    private int? UserId() => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
