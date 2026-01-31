using System;
using System.Collections.Generic;
using System.Text;

namespace CafeTime.Server.Common.Models
{
        public class Order
        {
            public int OrderId { get; set; }
            public string OrderType { get; set; }
            public int EmployeeId { get; set; }
            public string Status { get; set; }
            public DateTime CreatedDate { get; set; } // ADD THIS
            public List<OrderItem> Items { get; set; }

            public Order()
            {
                CreatedDate = DateTime.Now;
                Items = new List<OrderItem>();
            }
        }
    }

