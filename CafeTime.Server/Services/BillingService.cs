// Services/BillingService.cs
using CafeTime.Server.Common.DOTs;
using CafeTime.Server.Common.DTOs;
using CafeTime.Server.Common.Models;
using CafeTime.Server.PaymentStrategies;
using MySql.Data.MySqlClient;
using System.Text.Json;

namespace CafeTime.Server.Services
{
    public static class BillingService
    {
        public class BillRequest
        {
            public int OrderId { get; set; }
            public decimal TotalAmount { get; set; }
            public decimal Discount { get; set; }
        }

        public static Response MakePayment(Payment payment)
        {
            using var connection = DatabaseService.GetConnection();
            connection.Open();
            var transaction = connection.BeginTransaction();

            try
            {
                // Get bill details with current balance
                string billQuery = @"
                    SELECT 
                        b.FinalAmount,
                        b.BillId,
                        b.Status,
                        (SELECT COALESCE(SUM(AmountPaid), 0) FROM Payments WHERE BillId = b.BillId) as AmountPaidSoFar,
                        (b.FinalAmount - (SELECT COALESCE(SUM(AmountPaid), 0) FROM Payments WHERE BillId = b.BillId)) as BalanceDue
                    FROM Bills b 
                    WHERE b.BillId = @BillId
                    FOR UPDATE";

                using var billCmd = new MySqlCommand(billQuery, connection, transaction);
                billCmd.Parameters.AddWithValue("@BillId", payment.BillId);

                using var reader = billCmd.ExecuteReader();

                if (!reader.Read())
                {
                    transaction.Rollback();
                    return new Response { Success = false, Message = "Bill not found" };
                }

                decimal finalAmount = reader.GetDecimal("FinalAmount");
                decimal amountPaidSoFar = reader.GetDecimal("AmountPaidSoFar");
                decimal balanceDue = reader.GetDecimal("BalanceDue");
                string currentStatus = reader.GetString("Status");
                reader.Close();

                // Check if bill is already fully paid
                if (balanceDue <= 0)
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = $"Bill #{payment.BillId} has already been fully paid. Balance: ${balanceDue:F2}"
                    };
                }

                // Check if payment amount is valid
                if (payment.AmountPaid <= 0)
                {
                    transaction.Rollback();
                    return new Response { Success = false, Message = "Payment amount must be greater than 0" };
                }

                if (payment.AmountPaid > balanceDue)
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = $"Payment amount (${payment.AmountPaid:F2}) exceeds balance due (${balanceDue:F2})"
                    };
                }

                // Use payment strategy pattern
                PaymentContext paymentContext = new PaymentContext();
                IPaymentStrategy paymentStrategy;

                // Select strategy based on payment method
                switch (payment.PaymentMethod.ToUpper())
                {
                    case "CASH":
                        paymentStrategy = new CashPaymentStrategy();
                        break;
                    case "CREDIT CARD":
                    case "CARD":
                    case "CREDIT":
                        paymentStrategy = new CreditCardPaymentStrategy();
                        break;
                    case "ONLINE":
                    case "UPI":
                    case "NETBANKING":
                    case "DIGITAL":
                        paymentStrategy = new OnlinePaymentStrategy();
                        break;
                    default:
                        transaction.Rollback();
                        return new Response
                        {
                            Success = false,
                            Message = $"Invalid payment method: {payment.PaymentMethod}. Valid methods: Cash, Credit Card, Online"
                        };
                }

                paymentContext.SetPaymentStrategy(paymentStrategy);

                // Process payment with the strategy
                var paymentResult = paymentContext.ProcessPayment(
                    payment.AmountPaid,
                    payment.TransactionId ?? ""
                );

                if (!paymentResult.Success)
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = $"Payment processing failed: {paymentResult.Message}"
                    };
                }

                // Record payment with transaction fee
                string insertQuery = @"
                    INSERT INTO Payments (BillId, PaymentMethod, AmountPaid, TransactionId, TransactionFee) 
                    VALUES (@BillId, @PaymentMethod, @AmountPaid, @TransactionId, @TransactionFee)";

                using var insertCmd = new MySqlCommand(insertQuery, connection, transaction);
                insertCmd.Parameters.AddWithValue("@BillId", payment.BillId);
                insertCmd.Parameters.AddWithValue("@PaymentMethod", paymentResult.PaymentMethod);
                insertCmd.Parameters.AddWithValue("@AmountPaid", payment.AmountPaid);
                insertCmd.Parameters.AddWithValue("@TransactionId", paymentResult.TransactionId);
                insertCmd.Parameters.AddWithValue("@TransactionFee", paymentResult.TransactionFee);

                int rowsAffected = insertCmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    transaction.Rollback();
                    return new Response { Success = false, Message = "Failed to record payment in database" };
                }

                // Calculate new balance
                decimal newAmountPaidSoFar = amountPaidSoFar + payment.AmountPaid;
                decimal newBalanceDue = finalAmount - newAmountPaidSoFar;

                // Check if bill is now fully paid
                bool isFullyPaid = newBalanceDue <= 0;

                // Update bill status based on payment
                string newStatus = isFullyPaid ? "Paid" : "Partial";
                string updateBillQuery = "UPDATE Bills SET Status = @Status WHERE BillId = @BillId";
                using var updateCmd = new MySqlCommand(updateBillQuery, connection, transaction);
                updateCmd.Parameters.AddWithValue("@BillId", payment.BillId);
                updateCmd.Parameters.AddWithValue("@Status", newStatus);
                updateCmd.ExecuteNonQuery();

                // Prepare response data - FIXED: Use anonymous object instead of PaymentResultDto
                var responseData = new
                {
                    Success = true,
                    TransactionId = paymentResult.TransactionId,
                    PaymentMethod = paymentResult.PaymentMethod,
                    TransactionFee = paymentResult.TransactionFee,
                    NetAmount = payment.AmountPaid - paymentResult.TransactionFee,
                    AmountPaid = payment.AmountPaid,
                    NewBalanceDue = newBalanceDue,
                    IsFullyPaid = isFullyPaid,
                    PaymentDate = DateTime.Now,
                    BillStatus = newStatus
                };

                transaction.Commit();

                string successMessage = isFullyPaid
                    ? $"✅ Payment of ${payment.AmountPaid:F2} recorded successfully via {paymentResult.PaymentMethod}. Bill #{payment.BillId} is now FULLY PAID! 🎉"
                    : $"✅ Payment of ${payment.AmountPaid:F2} recorded successfully via {paymentResult.PaymentMethod}. Remaining balance: ${newBalanceDue:F2}";

                return new Response
                {
                    Success = true,
                    Message = successMessage,
                    Data = JsonSerializer.Serialize(responseData) // Fixed: Use anonymous object
                };
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new Response
                {
                    Success = false,
                    Message = $"Error processing payment: {ex.Message}"
                };
            }
        }

        public static Response GenerateBill(BillRequest billRequest)
        {
            using var connection = DatabaseService.GetConnection();
            connection.Open();
            var transaction = connection.BeginTransaction();

            try
            {
                // First, get order total and status from database
                string orderQuery = @"
                    SELECT 
                        SUM(oi.Quantity * oi.Price) as OrderTotal,
                        o.Status,
                        o.OrderId,
                        o.OrderType,
                        o.EmployeeId
                    FROM Orders o
                    JOIN OrderItems oi ON o.OrderId = oi.OrderId
                    WHERE o.OrderId = @OrderId
                    GROUP BY o.OrderId, o.Status, o.OrderType, o.EmployeeId";

                using var orderCmd = new MySqlCommand(orderQuery, connection, transaction);
                orderCmd.Parameters.AddWithValue("@OrderId", billRequest.OrderId);

                using var reader = orderCmd.ExecuteReader();

                if (!reader.Read())
                {
                    transaction.Rollback();
                    return new Response { Success = false, Message = "Order not found" };
                }

                decimal orderTotal = reader.GetDecimal("OrderTotal");
                string orderStatus = reader.GetString("Status");
                int orderId = reader.GetInt32("OrderId");
                string orderType = reader.GetString("OrderType");
                int employeeId = reader.GetInt32("EmployeeId");
                reader.Close();

                // Check if order is ready for billing
                if (orderStatus != "Ready")
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = $"Order status is '{orderStatus}'. Order must be marked as 'Ready' before billing."
                    };
                }

                // Use calculated total from order
                decimal totalAmount = orderTotal;
                decimal discount = billRequest.Discount;

                // Validate discount
                if (discount < 0 || discount > totalAmount)
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = $"Invalid discount amount. Must be between 0 and ${totalAmount:F2}"
                    };
                }

                // Calculate tax
                decimal taxableAmount = totalAmount - discount;
                decimal tax = taxableAmount * 0.10m;
                decimal finalAmount = taxableAmount + tax;

                // Check if bill already exists
                string checkBillQuery = "SELECT COUNT(*) FROM Bills WHERE OrderId = @OrderId";
                using var checkCmd = new MySqlCommand(checkBillQuery, connection, transaction);
                checkCmd.Parameters.AddWithValue("@OrderId", billRequest.OrderId);
                int billCount = Convert.ToInt32(checkCmd.ExecuteScalar());

                if (billCount > 0)
                {
                    transaction.Rollback();
                    return new Response
                    {
                        Success = false,
                        Message = "Bill already exists for this order. Use 'View Bill Details' instead."
                    };
                }

                // Use proper status value that matches your ENUM
                string billStatus = "Pending"; // This should match your Bills.Status ENUM

                // Insert bill with status - FIXED: Added BillDate parameter
                string billQuery = @"
                    INSERT INTO Bills (OrderId, TotalAmount, Tax, Discount, FinalAmount, Status, BillDate) 
                    VALUES (@OrderId, @TotalAmount, @Tax, @Discount, @FinalAmount, @Status, @BillDate);
                    SELECT LAST_INSERT_ID();";

                using var billCmd = new MySqlCommand(billQuery, connection, transaction);
                billCmd.Parameters.AddWithValue("@OrderId", billRequest.OrderId);
                billCmd.Parameters.AddWithValue("@TotalAmount", totalAmount);
                billCmd.Parameters.AddWithValue("@Tax", tax);
                billCmd.Parameters.AddWithValue("@Discount", discount);
                billCmd.Parameters.AddWithValue("@FinalAmount", finalAmount);
                billCmd.Parameters.AddWithValue("@Status", billStatus);
                billCmd.Parameters.AddWithValue("@BillDate", DateTime.Now); // Added this

                int billId = Convert.ToInt32(billCmd.ExecuteScalar());

                // Update order status to 'Billed'
                string updateOrder = "UPDATE Orders SET Status = 'Billed' WHERE OrderId = @OrderId";
                using var updateCmd = new MySqlCommand(updateOrder, connection, transaction);
                updateCmd.Parameters.AddWithValue("@OrderId", billRequest.OrderId);
                updateCmd.ExecuteNonQuery();

                // Get employee name
                string empQuery = "SELECT Username FROM Users WHERE UserId = @EmployeeId";
                using var empCmd = new MySqlCommand(empQuery, connection, transaction);
                empCmd.Parameters.AddWithValue("@EmployeeId", employeeId);
                string employeeName = empCmd.ExecuteScalar()?.ToString() ?? "Unknown";

                // Get bill details for response
                var billDetails = new
                {
                    BillId = billId,
                    OrderId = billRequest.OrderId,
                    OrderTotal = totalAmount,
                    Discount = discount,
                    Tax = tax,
                    FinalAmount = finalAmount,
                    BillDate = DateTime.Now,
                    OrderType = orderType,
                    EmployeeName = employeeName,
                    AmountPaidSoFar = 0.00m,
                    BalanceDue = finalAmount,
                    Status = billStatus
                };

                transaction.Commit();

                return new Response
                {
                    Success = true,
                    Message = $"✅ Bill #{billId} generated successfully!\n" +
                             $"📋 Order #{orderId} ({orderType})\n" +
                             $"💰 Order Total: ${totalAmount:F2}\n" +
                             $"🎫 Discount: ${discount:F2}\n" +
                             $"📊 Tax (10%): ${tax:F2}\n" +
                             $"💵 Final Amount: ${finalAmount:F2}\n" +
                             $"👤 Prepared by: {employeeName}",
                    Data = JsonSerializer.Serialize(billDetails)
                };
            }
            catch (MySqlException mysqlEx) when (mysqlEx.Number == 1406 || mysqlEx.Number == 1265)
            {
                transaction.Rollback();
                return new Response
                {
                    Success = false,
                    Message = $"Database error: Column 'Status' is too small. Please check Bills table structure."
                };
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new Response
                {
                    Success = false,
                    Message = $"Error generating bill: {ex.Message}"
                };
            }
        }

        // Rest of the methods remain the same...
        public static Response UpdateBillStatus(int billId, string status)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = "UPDATE Bills SET Status = @Status WHERE BillId = @BillId";
                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@BillId", billId);
                cmd.Parameters.AddWithValue("@Status", status);

                int rows = cmd.ExecuteNonQuery();

                return new Response
                {
                    Success = rows > 0,
                    Message = rows > 0 ? $"Bill #{billId} status updated to '{status}'" : "Bill not found"
                };
            }
            catch (Exception ex)
            {
                return new Response
                {
                    Success = false,
                    Message = $"Error updating bill status: {ex.Message}"
                };
            }
        }

        public static Response GetBillDetails(int billId)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"
                    SELECT 
                        b.BillId,
                        b.OrderId,
                        b.TotalAmount,
                        b.Tax,
                        b.Discount,
                        b.FinalAmount,
                        b.BillDate,
                        b.Status as BillStatus,
                        o.OrderType,
                        o.OrderDate,
                        u.Username as EmployeeName,
                        (SELECT COALESCE(SUM(AmountPaid), 0) FROM Payments WHERE BillId = b.BillId) as AmountPaidSoFar,
                        (b.FinalAmount - (SELECT COALESCE(SUM(AmountPaid), 0) FROM Payments WHERE BillId = b.BillId)) as BalanceDue
                    FROM Bills b
                    JOIN Orders o ON b.OrderId = o.OrderId
                    JOIN Users u ON o.EmployeeId = u.UserId
                    WHERE b.BillId = @BillId";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@BillId", billId);

                using var reader = cmd.ExecuteReader();

                if (reader.Read())
                {
                    var billDetails = new
                    {
                        BillId = reader.GetInt32("BillId"),
                        OrderId = reader.GetInt32("OrderId"),
                        TotalAmount = reader.GetDecimal("TotalAmount"),
                        Tax = reader.GetDecimal("Tax"),
                        Discount = reader.GetDecimal("Discount"),
                        FinalAmount = reader.GetDecimal("FinalAmount"),
                        BillDate = reader.GetDateTime("BillDate"),
                        BillStatus = reader.GetString("BillStatus"),
                        OrderType = reader.GetString("OrderType"),
                        OrderDate = reader.GetDateTime("OrderDate"),
                        EmployeeName = reader.GetString("EmployeeName"),
                        AmountPaidSoFar = reader.GetDecimal("AmountPaidSoFar"),
                        BalanceDue = reader.GetDecimal("BalanceDue")
                    };

                    return new Response
                    {
                        Success = true,
                        Message = "Bill details retrieved successfully",
                        Data = JsonSerializer.Serialize(billDetails)
                    };
                }
                else
                {
                    return new Response
                    {
                        Success = false,
                        Message = $"Bill #{billId} not found"
                    };
                }
            }
            catch (Exception ex)
            {
                return new Response
                {
                    Success = false,
                    Message = $"Error retrieving bill details: {ex.Message}"
                };
            }
        }

        public static Response GetPaymentHistory(int billId)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"
                    SELECT 
                        PaymentId,
                        PaymentMethod,
                        AmountPaid,
                        PaymentDate,
                        TransactionId,
                        TransactionFee
                    FROM Payments
                    WHERE BillId = @BillId
                    ORDER BY PaymentDate DESC";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@BillId", billId);

                using var reader = cmd.ExecuteReader();

                var payments = new List<object>();
                while (reader.Read())
                {
                    payments.Add(new
                    {
                        PaymentId = reader.GetInt32("PaymentId"),
                        PaymentMethod = reader.GetString("PaymentMethod"),
                        AmountPaid = reader.GetDecimal("AmountPaid"),
                        PaymentDate = reader.GetDateTime("PaymentDate"),
                        TransactionId = reader.GetString("TransactionId"),
                        TransactionFee = reader.GetDecimal("TransactionFee")
                    });
                }

                return new Response
                {
                    Success = true,
                    Message = payments.Count > 0 ? $"{payments.Count} payment(s) found" : "No payments found",
                    Data = JsonSerializer.Serialize(payments)
                };
            }
            catch (Exception ex)
            {
                return new Response
                {
                    Success = false,
                    Message = $"Error retrieving payment history: {ex.Message}"
                };
            }
        }

        public static Response GetOrderTotal(int orderId)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"
                    SELECT 
                        o.OrderId,
                        o.OrderType,
                        o.Status,
                        SUM(oi.Quantity * oi.Price) as TotalAmount,
                        COUNT(oi.MenuId) as ItemCount
                    FROM Orders o
                    LEFT JOIN OrderItems oi ON o.OrderId = oi.OrderId
                    WHERE o.OrderId = @OrderId
                    GROUP BY o.OrderId, o.OrderType, o.Status";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@OrderId", orderId);

                using var reader = cmd.ExecuteReader();

                if (reader.Read())
                {
                    var orderTotal = new
                    {
                        OrderId = reader.GetInt32("OrderId"),
                        OrderType = reader.GetString("OrderType"),
                        Status = reader.GetString("Status"),
                        TotalAmount = reader.IsDBNull(reader.GetOrdinal("TotalAmount")) ? 0 : reader.GetDecimal("TotalAmount"),
                        ItemCount = reader.GetInt32("ItemCount")
                    };

                    return new Response
                    {
                        Success = true,
                        Message = "Order total retrieved successfully",
                        Data = JsonSerializer.Serialize(orderTotal)
                    };
                }
                else
                {
                    return new Response
                    {
                        Success = false,
                        Message = $"Order #{orderId} not found"
                    };
                }
            }
            catch (Exception ex)
            {
                return new Response
                {
                    Success = false,
                    Message = $"Error retrieving order total: {ex.Message}"
                };
            }
        }
    }
}