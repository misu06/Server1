using CafeTime.Server.Common.DOTs;
using MySql.Data.MySqlClient;
using System.Text.Json;

namespace CafeTime.Server.Services
{
    public static class ProfitLossService
    {
        public static Response GetProfitLossReport(DateTime fromDate, DateTime toDate)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                // Get sales revenue
                string salesQuery = @"SELECT 
                                    COALESCE(SUM(b.FinalAmount), 0) as TotalSales
                                    FROM Bills b
                                    WHERE b.BillDate BETWEEN @FromDate AND @ToDate";

                using var salesCmd = new MySqlCommand(salesQuery, connection);
                salesCmd.Parameters.AddWithValue("@FromDate", fromDate);
                salesCmd.Parameters.AddWithValue("@ToDate", toDate);

                decimal totalSales = Convert.ToDecimal(salesCmd.ExecuteScalar());

                // Get expenses
                string expenseQuery = @"SELECT 
                                      COALESCE(SUM(e.Amount), 0) as TotalExpenses
                                      FROM Expenses e
                                      WHERE e.ExpenseDate BETWEEN @FromDate AND @ToDate";

                using var expenseCmd = new MySqlCommand(expenseQuery, connection);
                expenseCmd.Parameters.AddWithValue("@FromDate", fromDate);
                expenseCmd.Parameters.AddWithValue("@ToDate", toDate);

                decimal totalExpenses = Convert.ToDecimal(expenseCmd.ExecuteScalar());

                // Get salary expenses
                string salaryQuery = @"SELECT 
                                     COALESCE(SUM(s.NetSalary), 0) as TotalSalaries
                                     FROM Salaries s
                                     WHERE s.PaidDate BETWEEN @FromDate AND @ToDate
                                     AND s.Status = 'Paid'";

                using var salaryCmd = new MySqlCommand(salaryQuery, connection);
                salaryCmd.Parameters.AddWithValue("@FromDate", fromDate);
                salaryCmd.Parameters.AddWithValue("@ToDate", toDate);

                decimal totalSalaries = Convert.ToDecimal(salaryCmd.ExecuteScalar());

                // Calculate profit/loss
                decimal totalCost = totalExpenses + totalSalaries;
                decimal profitLoss = totalSales - totalCost;
                decimal profitMargin = totalSales > 0 ? (profitLoss / totalSales) * 100 : 0;

                var report = new
                {
                    Period = $"{fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}",
                    Sales = new
                    {
                        TotalSales = totalSales
                    },
                    Costs = new
                    {
                        Expenses = totalExpenses,
                        Salaries = totalSalaries,
                        TotalCost = totalCost
                    },
                    Summary = new
                    {
                        NetProfitLoss = profitLoss,
                        ProfitMargin = profitMargin,
                        Status = profitLoss >= 0 ? "Profit" : "Loss"
                    }
                };

                return new Response
                {
                    Success = true,
                    Message = "Profit/Loss report generated",
                    Data = JsonSerializer.Serialize(report)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        public static Response GetItemWiseProfit()
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"SELECT 
                                m.MenuId,
                                m.ItemName,
                                m.BuyingPrice,
                                m.Price,
                                m.ProfitMargin,
                                COALESCE(SUM(oi.Quantity), 0) as TotalSold,
                                COALESCE(SUM(oi.Quantity * oi.Price), 0) as TotalRevenue,
                                COALESCE(SUM(oi.Quantity * m.BuyingPrice), 0) as TotalCost,
                                (COALESCE(SUM(oi.Quantity * oi.Price), 0) - COALESCE(SUM(oi.Quantity * m.BuyingPrice), 0)) as TotalProfit
                                FROM Menu m
                                LEFT JOIN OrderItems oi ON m.MenuId = oi.MenuId
                                LEFT JOIN Orders o ON oi.OrderId = o.OrderId
                                WHERE m.IsAvailable = TRUE
                                GROUP BY m.MenuId
                                ORDER BY TotalProfit DESC";

                using var cmd = new MySqlCommand(query, connection);
                using var reader = cmd.ExecuteReader();

                var items = new List<object>();
                while (reader.Read())
                {
                    items.Add(new
                    {
                        MenuId = reader.GetInt32("MenuId"),
                        ItemName = reader.GetString("ItemName"),
                        BuyingPrice = reader.GetDecimal("BuyingPrice"),
                        SellingPrice = reader.GetDecimal("Price"),
                        ProfitMargin = reader.GetDecimal("ProfitMargin"),
                        TotalSold = reader.GetInt32("TotalSold"),
                        TotalRevenue = reader.GetDecimal("TotalRevenue"),
                        TotalCost = reader.GetDecimal("TotalCost"),
                        TotalProfit = reader.GetDecimal("TotalProfit")
                    });
                }

                return new Response
                {
                    Success = true,
                    Message = "Item-wise profit report generated",
                    Data = JsonSerializer.Serialize(items)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }
    }
}