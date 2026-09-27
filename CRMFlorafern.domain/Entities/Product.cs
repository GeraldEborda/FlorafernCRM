using System;
using System.Collections.Generic;
using System.Text;

namespace CRMFlorafern.domain.Entities
{
    public class Product : ITenantOwned
    {
        public int ProductId { get; set; }

        public int TenantId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
