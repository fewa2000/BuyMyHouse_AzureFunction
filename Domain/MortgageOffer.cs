using System.ComponentModel.DataAnnotations;

namespace Domain
{
    public class MortgageOffer
    {
        [Key]
        public int OfferId { get; set; }
        public int ApplicationId { get; set; }
        public decimal OfferedLoanAmount { get; set; }
        public decimal OfferedInterestRate { get; set; }
        public decimal OfferedMonthlyPayment { get; set; }
        public int OfferedTermYears { get; set; }
        public decimal TotalRepaymentAmount { get; set; }
        public DateTime OfferDate { get; set; } = DateTime.UtcNow;
        public DateTime ExpiryDate { get; set; }
        public bool IsAccepted { get; set; } = false;
        public string? OfferDocumentUrl { get; set; }

        public MortgageApplication MortgageApplication { get; set; }
    }
}
