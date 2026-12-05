using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Academic;
using ApecShield.Application.Features.Gradebook;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>Academic years, semesters and grading scales (F14, F11), managed by Admin.</summary>
internal static class AdminAcademicEndpoints
{
    public static void MapAdminAcademicEndpoints(this RouteGroupBuilder admin)
    {
        var years = admin.MapGroup("/academic-years");
        years.MapGet("/", async (IAcademicService service, CancellationToken ct) => TypedResults.Ok(await service.ListYearsAsync(ct)));
        years.MapPost("/", async (SaveAcademicYearRequest request, IAcademicService service, CancellationToken ct) =>
                (await service.CreateYearAsync(request, ct)).ToHttp())
            .Validate<SaveAcademicYearRequest>();
        years.MapPut("/{id:guid}", async (Guid id, SaveAcademicYearRequest request, IAcademicService service, CancellationToken ct) =>
                (await service.UpdateYearAsync(id, request, ct)).ToHttp())
            .Validate<SaveAcademicYearRequest>();
        years.MapDelete("/{id:guid}", async (Guid id, IAcademicService service, CancellationToken ct) =>
            (await service.DeleteYearAsync(id, ct)).ToHttp());

        var semesters = admin.MapGroup("/semesters");
        semesters.MapGet("/", async (IAcademicService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListSemestersAsync(ct)));
        semesters.MapPost("/", async (SaveSemesterRequest request, IAcademicService service, CancellationToken ct) =>
                (await service.CreateSemesterAsync(request, ct)).ToHttp())
            .Validate<SaveSemesterRequest>();
        semesters.MapPut("/{id:guid}", async (Guid id, SaveSemesterRequest request, IAcademicService service, CancellationToken ct) =>
                (await service.UpdateSemesterAsync(id, request, ct)).ToHttp())
            .Validate<SaveSemesterRequest>();
        semesters.MapDelete("/{id:guid}", async (Guid id, IAcademicService service, CancellationToken ct) =>
            (await service.DeleteSemesterAsync(id, ct)).ToHttp());
        semesters.MapPost("/{id:guid}/archive", async (Guid id, IAcademicService service, CancellationToken ct) =>
            (await service.ArchiveSemesterAsync(id, ct)).ToHttp());

        var scales = admin.MapGroup("/grading-scales");
        scales.MapGet("/", async (IGradingScaleService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        scales.MapPost("/", async (SaveGradingScaleRequest request, IGradingScaleService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<SaveGradingScaleRequest>();
        scales.MapPut("/{id:guid}", async (Guid id, SaveGradingScaleRequest request, IGradingScaleService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveGradingScaleRequest>();
        scales.MapDelete("/{id:guid}", async (Guid id, IGradingScaleService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, ct)).ToHttp());
    }
}
