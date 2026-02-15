namespace Domain
{
    public class House
    {
        public int HouseId { get; set; }
        public string Address { get; set; }
        public decimal Price { get; set; }
        public string Description { get; set; }
        public string? ImageUrl { get; set; }
        public int Bedrooms { get; set; }
        public int Bathrooms { get; set; }
        public double SquareMeters { get; set; }
        public bool IsAvailable { get; set; } = true;
        public DateTime ListedDate { get; set; } = DateTime.UtcNow;

        public ICollection<MortgageApplication> MortgageApplications { get; set; } = new List<MortgageApplication>();
    }
}
