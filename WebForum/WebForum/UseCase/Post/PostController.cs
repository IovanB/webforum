using Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebForumApi.Mapping;

namespace WebForumApi.UseCase.Post;

[Route("api/posts")]
public sealed class PostController(CrudService<Domain.Entities.Post> service, IAuthorizationService authorization)
    : CrudController<Domain.Entities.Post, PostInput, PostResponse>(service, authorization)
{
    protected override PostResponse Map(Domain.Entities.Post entity) =>
        ForumMapper.ToResponse(entity);
}
