using Domain.Entities;
using Riok.Mapperly.Abstractions;
using WebForumApi.UseCase.Category;
using WebForumApi.UseCase.Comment;
using WebForumApi.UseCase.Post;
using WebForumApi.UseCase.Topic;

namespace WebForumApi.Mapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Both)]
public static partial class ForumMapper
{
    public static partial CategoryResponse ToResponse(Category source);
    public static partial TopicResponse ToResponse(Topic source);
    public static partial PostResponse ToResponse(Post source);
    public static partial CommentResponse ToResponse(Comment source);
}
