using Disciplaner.Application.DTOs.Comment;
using Disciplaner.Application.DTOs.Label;
using Disciplaner.Application.DTOs.Member;
using Disciplaner.Application.DTOs.Project;
using Disciplaner.Application.DTOs.Sprint;
using Disciplaner.Application.DTOs.Ticket;
using Disciplaner.Application.DTOs.TicketStatus;
using Disciplaner.Application.Interfaces;

namespace Disciplaner.Mcp.Backend;

internal sealed class HttpProjectService(BackendApiClient api) : IProjectService
{
    public Task<IReadOnlyList<ProjectSummaryDto>> GetAllByUserAsync(string userId, CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<ProjectSummaryDto>>("api/projects", ct);

    public Task<ProjectDetailDto?> GetByIdAsync(Guid projectId, string requestingUserId, CancellationToken ct = default)
        => api.GetOrNullAsync<ProjectDetailDto>($"api/projects/{projectId}", ct);

    public Task<ProjectDetailDto> CreateAsync(string ownerId, CreateProjectRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<ProjectDetailDto> UpdateAsync(Guid projectId, string requestingUserId, UpdateProjectRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<ProjectDetailDto> UpdateDefaultsAsync(Guid projectId, string requestingUserId, UpdateProjectDefaultsRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteAsync(Guid projectId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<TicketStatusDto> AddStatusAsync(Guid projectId, string requestingUserId, CreateTicketStatusRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<TicketStatusDto> UpdateStatusAsync(Guid projectId, Guid statusId, string requestingUserId, UpdateTicketStatusRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteStatusAsync(Guid projectId, Guid statusId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
}

internal sealed class HttpProjectMemberService(BackendApiClient api) : IProjectMemberService
{
    public Task<IReadOnlyList<MemberDto>> GetMembersAsync(Guid projectId, string requestingUserId, CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<MemberDto>>($"api/projects/{projectId}/members", ct);

    public Task<MemberDto> AddMemberAsync(Guid projectId, string requestingUserId, AddMemberRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<MemberDto> UpdateMemberRoleAsync(Guid projectId, string targetUserId, string requestingUserId, UpdateMemberRoleRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task RemoveMemberAsync(Guid projectId, string targetUserId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
}

internal sealed class HttpLabelService(BackendApiClient api) : ILabelService
{
    public Task<IReadOnlyList<LabelDto>> GetAllAsync(CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<LabelDto>>("api/labels", ct);

    public Task<LabelDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<LabelItemsDto?> GetItemsByIdAsync(Guid id, string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<LabelDto> CreateAsync(CreateLabelRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<LabelDto> UpdateAsync(Guid id, UpdateLabelRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteAsync(Guid id, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task AttachToTicketAsync(Guid labelId, Guid ticketId, string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DetachFromTicketAsync(Guid labelId, Guid ticketId, string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task AttachToBoardAsync(Guid labelId, Guid boardId, string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DetachFromBoardAsync(Guid labelId, Guid boardId, string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
}

internal sealed class HttpSprintService(BackendApiClient api) : ISprintService
{
    public Task<SprintDetailDto?> GetByIdAsync(Guid sprintId, string requestingUserId, CancellationToken ct = default)
        => api.GetOrNullAsync<SprintDetailDto>($"api/sprints/{sprintId}", ct);

    public Task<IReadOnlyList<SprintDto>> GetByProjectAsync(Guid projectId, string requestingUserId, CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<SprintDto>>($"api/projects/{projectId}/sprints", ct);

    public Task<SprintDto> CreateAsync(Guid projectId, string requestingUserId, CreateSprintRequest request, CancellationToken ct = default)
        => api.PostAsync<CreateSprintRequest, SprintDto>($"api/projects/{projectId}/sprints", request, ct);

    public Task<SprintDto> UpdateAsync(Guid sprintId, string requestingUserId, UpdateSprintRequest request, CancellationToken ct = default)
        => api.PutAsync<UpdateSprintRequest, SprintDto>($"api/sprints/{sprintId}", request, ct);

    public Task<SprintDto> StartAsync(Guid sprintId, string requestingUserId, StartSprintRequest request, CancellationToken ct = default)
        => api.PutAsync<StartSprintRequest, SprintDto>($"api/sprints/{sprintId}/start", request, ct);

    public Task<SprintDto> CloseAsync(Guid sprintId, string requestingUserId, CancellationToken ct = default)
        => api.PutEmptyAsync<SprintDto>($"api/sprints/{sprintId}/close", ct);

    public Task<IReadOnlyList<SprintDto>> GetActiveForUserAsync(string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<IReadOnlyList<SprintDto>> GetWithDatesForUserAsync(string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteAsync(Guid sprintId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
}

internal sealed class HttpTicketService(BackendApiClient api) : ITicketService
{
    public Task<IReadOnlyList<TicketDto>> GetBySprintAsync(Guid sprintId, string requestingUserId, CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<TicketDto>>($"api/sprints/{sprintId}/tickets", ct);

    public Task<TicketDto?> GetByIdAsync(Guid ticketId, string requestingUserId, CancellationToken ct = default)
        => api.GetOrNullAsync<TicketDto>($"api/tickets/{ticketId}", ct);

    public Task<TicketDto?> GetByRefAsync(string projectKey, int ticketNumber, string requestingUserId, CancellationToken ct = default)
        => api.GetOrNullAsync<TicketDto>($"api/tickets/by-ref/{Uri.EscapeDataString(projectKey)}/{ticketNumber}", ct);

    public Task<TicketDto> CreateAsync(Guid projectId, string requestingUserId, CreateTicketRequest request, CancellationToken ct = default)
        => api.PostAsync<CreateTicketRequest, TicketDto>($"api/projects/{projectId}/tickets", request, ct);

    public Task<TicketDto> UpdateAsync(Guid ticketId, string requestingUserId, UpdateTicketRequest request, CancellationToken ct = default)
        => api.PutAsync<UpdateTicketRequest, TicketDto>($"api/tickets/{ticketId}", request, ct);

    public Task<TicketDto> ChangeStatusAsync(Guid ticketId, string requestingUserId, ChangeTicketStatusRequest request, CancellationToken ct = default)
        => api.PutAsync<ChangeTicketStatusRequest, TicketDto>($"api/tickets/{ticketId}/status", request, ct);

    public Task<TicketDto> MoveToSprintAsync(Guid ticketId, string requestingUserId, MoveTicketToSprintRequest request, CancellationToken ct = default)
        => api.PutAsync<MoveTicketToSprintRequest, TicketDto>($"api/tickets/{ticketId}/sprint", request, ct);

    public async Task<TicketSearchResult> SearchAsync(TicketSearchQuery query, string requestingUserId, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (query.SprintId.HasValue) qs.Add($"sprintId={query.SprintId.Value}");
        if (query.StatusCategory.HasValue) qs.Add($"statusCategory={query.StatusCategory.Value}");
        if (query.Type.HasValue) qs.Add($"type={query.Type.Value}");
        if (!string.IsNullOrWhiteSpace(query.AssigneeId)) qs.Add($"assigneeId={Uri.EscapeDataString(query.AssigneeId)}");
        if (query.AssignedToMe) qs.Add("mine=true");
        if (query.ReportedByMe) qs.Add("reportedByMe=true");
        qs.Add($"limit={query.Limit}");
        qs.Add($"offset={query.Offset}");

        var basePath = query.ProjectId.HasValue
            ? $"api/projects/{query.ProjectId.Value}/tickets"
            : "api/tickets";

        var url = qs.Count > 0 ? $"{basePath}?{string.Join('&', qs)}" : basePath;
        var (items, totalCount) = await api.GetPagedAsync<IReadOnlyList<TicketDto>>(url, ct);
        return new TicketSearchResult(items, totalCount);
    }

    public Task<IReadOnlyList<TicketDto>> GetBacklogAsync(Guid projectId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<IReadOnlyList<TicketDto>> GetAssignedToMeAsync(string userId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteAsync(Guid ticketId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
}

internal sealed class HttpCommentService(BackendApiClient api) : ICommentService
{
    public Task<IReadOnlyList<CommentDto>> GetByTicketAsync(Guid ticketId, string requestingUserId, CancellationToken ct = default)
        => api.GetRequiredAsync<IReadOnlyList<CommentDto>>($"api/tickets/{ticketId}/comments", ct);

    public Task<CommentDto> CreateForTicketAsync(Guid ticketId, string authorId, CreateCommentRequest request, CancellationToken ct = default)
        => api.PostAsync<CreateCommentRequest, CommentDto>($"api/tickets/{ticketId}/comments", request, ct);

    public Task<IReadOnlyList<CommentDto>> GetByCardAsync(Guid cardId, string requestingUserId, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<CommentDto> CreateAsync(Guid cardId, string authorId, CreateCommentRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task<CommentDto> UpdateAsync(Guid commentId, string requestingUserId, UpdateCommentRequest request, CancellationToken ct = default)
        => throw new NotSupportedException();
    public Task DeleteAsync(Guid commentId, string requestingUserId, bool isAdmin, CancellationToken ct = default)
        => throw new NotSupportedException();
}
