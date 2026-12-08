using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Application.UseCases;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebForumApi.Security;

namespace WebForumApi.UseCase;

[ApiController]
[Authorize]
public abstract class CrudController<T, TInput, TResponse>(CrudService<T> service, IAuthorizationService authorization)
    : ControllerBase where T : Entity where TInput : IEntityInput<T>
{
    protected abstract TResponse Map(T entity);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TResponse>>> List(
        [FromQuery, Range(1, 1000000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var entities = await service.List(page, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(entities.Select(Map).ToList());
    }

    [HttpGet("{id:int:min(1)}")]
    public async Task<ActionResult<TResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var entity = await service.Find(id, cancellationToken).ConfigureAwait(false);
        return entity is null ? NotFound() : Ok(Map(entity));
    }

    [HttpPost]
    public async Task<ActionResult<TResponse>> Create([FromBody] TInput input, CancellationToken cancellationToken)
    {
        if (!typeof(OwnedEntity).IsAssignableFrom(typeof(T)) && !ForumPolicies.IsModerator(User)) return Forbid();
        var entity = input.Create();
        if (entity is OwnedEntity owned) owned.AssignAuthor(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await service.Create(entity, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = entity.Id }, Map(entity));
    }

    [HttpPut("{id:int:min(1)}")]
    public async Task<IActionResult> Update(int id, [FromBody] TInput input, CancellationToken cancellationToken)
    {
        var entity = await service.Find(id, cancellationToken).ConfigureAwait(false);
        if (entity is null) return NotFound();
        if (!await CanEdit(entity).ConfigureAwait(false)) return Forbid();
        input.Apply(entity);
        await service.Update(entity, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    [HttpDelete("{id:int:min(1)}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var entity = await service.Find(id, cancellationToken).ConfigureAwait(false);
        if (entity is null) return NotFound();
        if (!await CanEdit(entity).ConfigureAwait(false)) return Forbid();
        await service.Delete(entity, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    private async Task<bool> CanEdit(T entity) => entity is OwnedEntity owned
        ? (await authorization.AuthorizeAsync(User, owned, ForumPolicies.EditContent).ConfigureAwait(false)).Succeeded
        : (await authorization.AuthorizeAsync(User, ForumPolicies.Moderate).ConfigureAwait(false)).Succeeded;
}
