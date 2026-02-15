using System.ComponentModel.DataAnnotations;

namespace Domain
{
    public enum MortgageApplicationStatus
    {
        Pending,
        UnderReview,
        Approved,
        Rejected,
        OfferSent,
        Accepted,
        Expired
    }

    public class MortgageApplication
    {
        [Key]
        public int ApplicationId { get; set; }
        public int HouseId { get; set; }
        public int CustomerId { get; set; }
        public decimal LoanAmount { get; set; }
        public decimal InterestRate { get; set; }
        public decimal MonthlyPayment { get; set; }
        public int LoanTermYears { get; set; } = 30;
        public decimal DownPayment { get; set; }
        public MortgageApplicationStatus Status { get; set; } = MortgageApplicationStatus.Pending;
        public DateTime ApplicationDate { get; set; } = DateTime.UtcNow;
        public DateTime? ProcessedDate { get; set; }
        public DateTime? OfferExpiryDate { get; set; }
        public string? Notes { get; set; }

        public House House { get; set; }
        public Customer Customer { get; set; }
        public MortgageOffer? MortgageOffer { get; set; }
    }
}
