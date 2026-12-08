using Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebForumApi.Mapping;

namespace WebForumApi.UseCase.Topic;

[Route("api/topics")]
public sealed class TopicController(CrudService<Domain.Entities.Topic> service, IAuthorizationService authorization)
    : CrudController<Domain.Entities.Topic, TopicInput, TopicResponse>(service, authorization)
{
    protected override TopicResponse Map(Domain.Entities.Topic entity) =>
        ForumMapper.ToResponse(entity);
}
