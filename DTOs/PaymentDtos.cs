using DiplomnyProject.Server.Models;

namespace DiplomnyProject.Server.DTOs;

public class CreatePaymentRequest
{
    public int BookingId { get; set; }
}

public class ChangePaymentStatusRequest
{
    public PaymentStatus Status { get; set; }

    public string? ProviderTransactionId { get; set; }
}