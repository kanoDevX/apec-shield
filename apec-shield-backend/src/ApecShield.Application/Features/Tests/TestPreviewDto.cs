using ApecShield.Application.Features.Questions;

namespace ApecShield.Application.Features.Tests;

/// <summary>Teacher preview: the test and every question with its answer key. Never creates an attempt.</summary>
public sealed record TestPreviewDto(TestDto Test, IReadOnlyList<TeacherQuestionDto> Questions);
