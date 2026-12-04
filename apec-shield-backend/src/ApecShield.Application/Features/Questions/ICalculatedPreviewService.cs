using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Questions;

public interface ICalculatedPreviewService
{
    Result<CalculatedPreviewDto> Preview(CalculatedPreviewRequest request);
}
