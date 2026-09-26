using System;
using System.Collections.Generic;

namespace CRMFlorafern.Models
{
    public class CustomerDto
    {
        public int CustomerId { get; set; }
        public int CompanyId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public decimal OutstandingBalance { get; set; }
        public int LoyaltyPoints { get; set; }

        public ICollection<object> Occasions { get; set; } = new List<object>();
    }
}
