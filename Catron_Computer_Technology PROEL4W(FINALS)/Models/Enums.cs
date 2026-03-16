// ============================================================
//  Enums.cs
//  Namespace: Catron_Computer_Technology_PROEL4W_FINALS_.Models
//
//  Purpose:
//    Defines all shared enumeration types used across the
//    Catron Computer Technology data models.
//
//  Contents:
//    - OrderStatus   : lifecycle stages of an order
//    - PaymentMethod : checkout payment options
//    - PaymentStatus : whether a payment has been received
//    - ReturnStatus  : admin decision on a return/refund request
// ============================================================

namespace Catron_Computer_Technology_PROEL4W_FINALS_.Models
{
    // ══════════════════════════════════════════════════════════════
    //  ORDER STATUS
    //  Tracks an order through its full lifecycle from placement
    //  to completion or cancellation.
    // ══════════════════════════════════════════════════════════════
    public enum OrderStatus
    {
        ToPay,          // Placed but not yet paid
        ToShip,         // Paid; being packed for dispatch
        ToReceive,      // Dispatched; in transit to customer
        ToReview,       // Delivered; customer can leave a review
        Completed,      // Review submitted; order fully done
        ReturnRefund,   // Customer raised a return/refund request
        Cancelled       // Cancelled before dispatch
    }

    // ══════════════════════════════════════════════════════════════
    //  PAYMENT METHOD
    //  Options presented to the customer at checkout.
    // ══════════════════════════════════════════════════════════════
    public enum PaymentMethod
    {
        Cash,           // Cash on delivery
        DebitCard,      // Debit card payment
        CreditCard,     // Credit card payment
        GCash           // GCash mobile wallet (requires reference number)
    }

    // ══════════════════════════════════════════════════════════════
    //  PAYMENT STATUS
    //  Whether the payment for an order has been received.
    // ══════════════════════════════════════════════════════════════
    public enum PaymentStatus
    {
        Pending,        // Awaiting payment confirmation
        Paid,           // Successfully charged / confirmed
        Failed,         // Payment attempt failed or was rejected
        Refunded        // Money returned to the customer
    }

    // ══════════════════════════════════════════════════════════════
    //  RETURN STATUS
    //  Admin decision on a customer's return/refund request.
    // ══════════════════════════════════════════════════════════════
    public enum ReturnStatus
    {
        Pending,        // Awaiting admin review
        Approved,       // Admin approved; refund being processed
        Rejected,       // Admin denied the request
        Completed       // Refund or replacement has been fulfilled
    }
}
