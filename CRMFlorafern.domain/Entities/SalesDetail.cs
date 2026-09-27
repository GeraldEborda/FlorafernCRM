using System;
using System.Collections.Generic;
using System.Text;

namespace CRMFlorafern.domain.Entities
{
    public class SalesDetail : ITenantOwned
    {
        public int SalesDetailId { get; set; }

        public int TenantId { get; set; }

        public int SalesTransactionId { get; set; }

        public int ProductId { get; set; }

        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public decimal Discount { get; set; }

        public decimal Subtotal { get; set; }

        public SalesTransaction? SalesTransaction { get; set; }

        public Product? Product { get; set; }
    }
}
