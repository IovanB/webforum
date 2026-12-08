using Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebForumApi.Mapping;

namespace WebForumApi.UseCase.Category;

[Route("api/categories")]
public sealed class CategoryController(CrudService<Domain.Entities.Category> service, IAuthorizationService authorization)
    : CrudController<Domain.Entities.Category, CategoryInput, CategoryResponse>(service, authorization)
{
    protected override CategoryResponse Map(Domain.Entities.Category entity) =>
        ForumMapper.ToResponse(entity);
}
