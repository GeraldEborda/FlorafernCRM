using System;

namespace CRMFlorafern.domain.Entities
{
    public class CustomerOccasion : ITenantOwned
    {
        public int CustomerOccasionId { get; set; }

        public int TenantId { get; set; }
        public int CustomerId { get; set; }
        public string OccasionType { get; set; } = string.Empty; // Birthday, Anniversary, Other
        public string? PersonAssociated { get; set; }
        public DateTime OccasionDate { get; set; }
        public bool ReminderEnabled { get; set; } = false;

        public Customer? Customer { get; set; }
    }
}
