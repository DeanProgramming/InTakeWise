namespace InTakeWise.Models;

public sealed class ReceiptSubmission
{
    public long Id { get; set; }
    public required string UserId { get; set; }
    public Guid SubmissionId { get; set; }
    public required byte[] PayloadHash { get; set; }
}
