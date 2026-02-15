using System.Text.Json;
using DAL;
using Domain;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BuyMyHouseMortgageFunctions
{
    /// <summary>
    /// Timer-triggered function that runs at the end of each day (11:59 PM)
    /// to batch-process all pending mortgage applications.
    /// </summary>
    public class ProccessMortgage
    {
        private readonly ILogger _logger;
        private readonly ApplicationDbContext _context;

        public ProccessMortgage(ILoggerFactory loggerFactory, ApplicationDbContext context)
        {
            _logger = loggerFactory.CreateLogger<ProccessMortgage>();
            _context = context;
        }

        // Runs daily at 11:59 PM to batch-process pending applications
        [Function("ProcessMortgageBatch")]
        public async Task RunBatch([TimerTrigger("0 59 23 * * *")] MyInfo myTimer)
        {
            _logger.LogInformation("Mortgage batch processing started at: {Time}", DateTime.UtcNow);

            var pendingApplications = await _context.MortgageApplications
                .Include(m => m.Customer)
                .Include(m => m.House)
                .Where(m => m.Status == MortgageApplicationStatus.Pending)
                .ToListAsync();

            _logger.LogInformation("Found {Count} pending mortgage applications to process", pendingApplications.Count);

            foreach (var application in pendingApplications)
            {
                try
                {
                    await ProcessSingleApplication(application);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing application {ApplicationId}", application.ApplicationId);
                }
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("Mortgage batch processing completed. Processed {Count} applications", pendingApplications.Count);
        }

        // Queue-triggered function for individual mortgage application processing
        [Function("ProcessMortgageQueue")]
        public async Task RunQueue(
            [QueueTrigger("mortgage-processing", Connection = "AzureWebJobsStorage")] string message)
        {
            _logger.LogInformation("Processing mortgage from queue: {Message}", message);

            var queueMessage = JsonSerializer.Deserialize<QueueMessage>(message);
            if (queueMessage == null)
            {
                _logger.LogWarning("Could not deserialize queue message");
                return;
            }

            var application = await _context.MortgageApplications
                .Include(m => m.Customer)
                .Include(m => m.House)
                .FirstOrDefaultAsync(m => m.ApplicationId == queueMessage.ApplicationId);

            if (application == null)
            {
                _logger.LogWarning("Application {ApplicationId} not found", queueMessage.ApplicationId);
                return;
            }

            if (application.Status != MortgageApplicationStatus.Pending)
            {
                _logger.LogInformation("Application {ApplicationId} already processed with status {Status}",
                    application.ApplicationId, application.Status);
                return;
            }

            application.Status = MortgageApplicationStatus.UnderReview;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Application {ApplicationId} set to UnderReview", application.ApplicationId);
        }

        private async Task ProcessSingleApplication(MortgageApplication application)
        {
            _logger.LogInformation("Processing application {ApplicationId} for customer {CustomerId}",
                application.ApplicationId, application.CustomerId);

            // Evaluate mortgage eligibility based on financial criteria
            bool isApproved = EvaluateMortgageEligibility(application);

            if (isApproved)
            {
                application.Status = MortgageApplicationStatus.Approved;
                application.ProcessedDate = DateTime.UtcNow;

                // Generate mortgage offer
                var offer = GenerateMortgageOffer(application);
                _context.MortgageOffers.Add(offer);

                application.OfferExpiryDate = offer.ExpiryDate;

                _logger.LogInformation("Application {ApplicationId} APPROVED. Offer generated with rate {Rate}%",
                    application.ApplicationId, offer.OfferedInterestRate);
            }
            else
            {
                application.Status = MortgageApplicationStatus.Rejected;
                application.ProcessedDate = DateTime.UtcNow;
                application.Notes = "Application does not meet the minimum eligibility criteria.";

                _logger.LogInformation("Application {ApplicationId} REJECTED", application.ApplicationId);
            }
        }

        private bool EvaluateMortgageEligibility(MortgageApplication application)
        {
            var customer = application.Customer;

            // Rule 1: Annual income must be at least 3x the annual mortgage payment
            var annualPayment = application.MonthlyPayment * 12;
            if (customer.AnnualIncome < annualPayment * 3)
                return false;

            // Rule 2: Loan amount should not exceed 5x annual income
            if (application.LoanAmount > customer.AnnualIncome * 5)
                return false;

            // Rule 3: Down payment must be at least 10% of house price
            if (application.DownPayment < application.House.Price * 0.1m)
                return false;

            // Rule 4: Monthly payment should not exceed 35% of monthly income
            var monthlyIncome = customer.AnnualIncome / 12;
            if (application.MonthlyPayment > monthlyIncome * 0.35m)
                return false;

            return true;
        }

        private MortgageOffer GenerateMortgageOffer(MortgageApplication application)
        {
            var totalRepayment = application.MonthlyPayment * application.LoanTermYears * 12;

            return new MortgageOffer
            {
                ApplicationId = application.ApplicationId,
                OfferedLoanAmount = application.LoanAmount,
                OfferedInterestRate = application.InterestRate,
                OfferedMonthlyPayment = application.MonthlyPayment,
                OfferedTermYears = application.LoanTermYears,
                TotalRepaymentAmount = totalRepayment,
                OfferDate = DateTime.UtcNow,
                ExpiryDate = DateTime.UtcNow.AddDays(7), // Offer valid for 7 days
                IsAccepted = false
            };
        }
    }

    public class QueueMessage
    {
        public int ApplicationId { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public class MyInfo
    {
        public MyScheduleStatus ScheduleStatus { get; set; }
        public bool IsPastDue { get; set; }
    }

    public class MyScheduleStatus
    {
        public DateTime Last { get; set; }
        public DateTime Next { get; set; }
        public DateTime LastUpdated { get; set; }
    }
}
