using Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebForumApi.Mapping;

namespace WebForumApi.UseCase.Comment;

[Route("api/comments")]
public sealed class CommentController(CrudService<Domain.Entities.Comment> service, IAuthorizationService authorization)
    : CrudController<Domain.Entities.Comment, CommentInput, CommentResponse>(service, authorization)
{
    protected override CommentResponse Map(Domain.Entities.Comment entity) =>
        ForumMapper.ToResponse(entity);
}
