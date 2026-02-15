using Microsoft.AspNetCore.Mvc;
using DAL;
using Domain;
using Microsoft.EntityFrameworkCore;
using Azure.Storage.Queues;
using System.Text.Json;

namespace BuyMyHouse.Controllers
{
    [Route("api/mortgage-applications")]
    [ApiController]
    public class MortgageApplicationController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly ILogger<MortgageApplicationController> _logger;

        public MortgageApplicationController(
            ApplicationDbContext context,
            IConfiguration configuration,
            ILogger<MortgageApplicationController> logger)
        {
            _context = context;
            _configuration = configuration;
            _logger = logger;
        }

        // GET: api/mortgage-applications
        [HttpGet]
        public async Task<ActionResult<IEnumerable<MortgageApplication>>> GetApplications()
        {
            return await _context.MortgageApplications
                .Include(m => m.House)
                .Include(m => m.Customer)
                .Include(m => m.MortgageOffer)
                .ToListAsync();
        }

        // GET: api/mortgage-applications/5
        [HttpGet("{id}")]
        public async Task<ActionResult<MortgageApplication>> GetApplication(int id)
        {
            var application = await _context.MortgageApplications
                .Include(m => m.House)
                .Include(m => m.Customer)
                .Include(m => m.MortgageOffer)
                .FirstOrDefaultAsync(m => m.ApplicationId == id);

            if (application == null)
                return NotFound();

            return application;
        }

        // POST: api/mortgage-applications
        [HttpPost]
        public async Task<ActionResult<MortgageApplication>> PostApplication(MortgageApplication application)
        {
            // Validate that the house and customer exist
            var house = await _context.Houses.FindAsync(application.HouseId);
            if (house == null)
                return BadRequest("House not found.");

            if (!house.IsAvailable)
                return BadRequest("House is no longer available.");

            var customer = await _context.Customers.FindAsync(application.CustomerId);
            if (customer == null)
                return BadRequest("Customer not found.");

            // Calculate mortgage details
            application.ApplicationDate = DateTime.UtcNow;
            application.Status = MortgageApplicationStatus.Pending;

            if (application.DownPayment <= 0)
                application.DownPayment = house.Price * 0.2m; // Default 20% down payment

            application.LoanAmount = house.Price - application.DownPayment;

            if (application.InterestRate <= 0)
                application.InterestRate = CalculateInterestRate(customer.AnnualIncome, application.LoanAmount);

            application.MonthlyPayment = CalculateMonthlyPayment(
                application.LoanAmount, application.InterestRate, application.LoanTermYears);

            _context.MortgageApplications.Add(application);
            await _context.SaveChangesAsync();

            // Send message to queue for async processing
            await SendToProcessingQueue(application.ApplicationId);

            _logger.LogInformation("Mortgage application {ApplicationId} created for customer {CustomerId}",
                application.ApplicationId, application.CustomerId);

            return CreatedAtAction(nameof(GetApplication), new { id = application.ApplicationId }, application);
        }

        // PUT: api/mortgage-applications/5/status
        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateApplicationStatus(int id, [FromBody] MortgageApplicationStatus status)
        {
            var application = await _context.MortgageApplications.FindAsync(id);
            if (application == null)
                return NotFound();

            application.Status = status;
            if (status == MortgageApplicationStatus.Approved || status == MortgageApplicationStatus.Rejected)
                application.ProcessedDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // GET: api/mortgage-applications/5/offer
        [HttpGet("{id}/offer")]
        public async Task<ActionResult<MortgageOffer>> GetMortgageOffer(int id)
        {
            var offer = await _context.MortgageOffers
                .FirstOrDefaultAsync(o => o.ApplicationId == id);

            if (offer == null)
                return NotFound("No offer found for this application.");

            // Check if offer has expired
            if (offer.ExpiryDate < DateTime.UtcNow)
                return BadRequest("This mortgage offer has expired.");

            return offer;
        }

        // DELETE: api/mortgage-applications/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteApplication(int id)
        {
            var application = await _context.MortgageApplications.FindAsync(id);
            if (application == null)
                return NotFound();

            _context.MortgageApplications.Remove(application);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private decimal CalculateInterestRate(decimal annualIncome, decimal loanAmount)
        {
            // Simple interest rate calculation based on income-to-loan ratio
            var ratio = loanAmount / annualIncome;
            if (ratio <= 3) return 3.5m;
            if (ratio <= 4) return 4.0m;
            if (ratio <= 5) return 4.5m;
            return 5.0m;
        }

        private decimal CalculateMonthlyPayment(decimal loanAmount, decimal annualRate, int termYears)
        {
            var monthlyRate = annualRate / 100m / 12m;
            var totalPayments = termYears * 12;

            if (monthlyRate == 0)
                return loanAmount / totalPayments;

            var payment = loanAmount *
                (monthlyRate * (decimal)Math.Pow((double)(1 + monthlyRate), totalPayments)) /
                ((decimal)Math.Pow((double)(1 + monthlyRate), totalPayments) - 1);

            return Math.Round(payment, 2);
        }

        private async Task SendToProcessingQueue(int applicationId)
        {
            try
            {
                var connectionString = _configuration["AzureQueues:ConnectionString"];
                if (string.IsNullOrEmpty(connectionString))
                {
                    _logger.LogWarning("Queue connection string not configured. Skipping queue message.");
                    return;
                }

                var queueClient = new QueueClient(connectionString, "mortgage-processing");
                await queueClient.CreateIfNotExistsAsync();

                var message = JsonSerializer.Serialize(new { ApplicationId = applicationId, Timestamp = DateTime.UtcNow });
                await queueClient.SendMessageAsync(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(message)));

                _logger.LogInformation("Sent application {ApplicationId} to processing queue", applicationId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send application {ApplicationId} to queue", applicationId);
            }
        }
    }
}
