namespace Domain
{
    public class Customer
    {
        public int CustomerId { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string? PhoneNumber { get; set; }
        public decimal AnnualIncome { get; set; }
        public decimal MonthlyExpenses { get; set; }
        public string? EmploymentStatus { get; set; }
        public DateTime DateOfBirth { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        public ICollection<MortgageApplication> MortgageApplications { get; set; } = new List<MortgageApplication>();
    }
}
