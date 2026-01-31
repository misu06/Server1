using CafeTime.Server.Common.DOTs;
using MySql.Data.MySqlClient;
using System.Text.Json;

namespace CafeTime.Server.Services
{
    public static class ExpenseService
    {
        public class ExpenseRecord
        {
            public int ExpenseId { get; set; }
            public string ExpenseType { get; set; }
            public string Description { get; set; }
            public decimal Amount { get; set; }
            public DateTime ExpenseDate { get; set; }
            public int AddedBy { get; set; }
        }

        public class SalaryRecord
        {
            public int SalaryId { get; set; }
            public int EmployeeId { get; set; }
            public string Month { get; set; }
            public int Year { get; set; }
            public decimal BasicSalary { get; set; }
            public decimal Allowances { get; set; }
            public decimal Deductions { get; set; }
            public decimal NetSalary { get; set; }
            public DateTime? PaidDate { get; set; }
            public string Status { get; set; }
        }

        // Add Expense
        public static Response AddExpense(ExpenseRecord expense)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"INSERT INTO Expenses (ExpenseType, Description, Amount, AddedBy) 
                               VALUES (@ExpenseType, @Description, @Amount, @AddedBy)";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@ExpenseType", expense.ExpenseType);
                cmd.Parameters.AddWithValue("@Description", expense.Description);
                cmd.Parameters.AddWithValue("@Amount", expense.Amount);
                cmd.Parameters.AddWithValue("@AddedBy", expense.AddedBy);

                int rows = cmd.ExecuteNonQuery();

                return new Response
                {
                    Success = rows > 0,
                    Message = rows > 0 ? "Expense added successfully" : "Failed to add expense"
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Get Expenses
        public static Response GetExpenses(DateTime? fromDate = null, DateTime? toDate = null)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"SELECT 
                                e.ExpenseId,
                                e.ExpenseType,
                                e.Description,
                                e.Amount,
                                e.ExpenseDate,
                                u.Username as AddedByUser
                                FROM Expenses e
                                JOIN Users u ON e.AddedBy = u.UserId
                                WHERE 1=1";

                if (fromDate.HasValue)
                {
                    query += " AND e.ExpenseDate >= @FromDate";
                }
                if (toDate.HasValue)
                {
                    query += " AND e.ExpenseDate <= @ToDate";
                }

                query += " ORDER BY e.ExpenseDate DESC";

                using var cmd = new MySqlCommand(query, connection);
                if (fromDate.HasValue)
                    cmd.Parameters.AddWithValue("@FromDate", fromDate.Value);
                if (toDate.HasValue)
                    cmd.Parameters.AddWithValue("@ToDate", toDate.Value);

                using var reader = cmd.ExecuteReader();

                var expenses = new List<object>();
                while (reader.Read())
                {
                    expenses.Add(new
                    {
                        ExpenseId = reader.GetInt32("ExpenseId"),
                        ExpenseType = reader.GetString("ExpenseType"),
                        Description = reader.GetString("Description"),
                        Amount = reader.GetDecimal("Amount"),
                        ExpenseDate = reader.GetDateTime("ExpenseDate"),
                        AddedByUser = reader.GetString("AddedByUser")
                    });
                }

                return new Response
                {
                    Success = true,
                    Message = $"Found {expenses.Count} expense records",
                    Data = JsonSerializer.Serialize(expenses)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Add Salary Record
        public static Response AddSalaryRecord(SalaryRecord salary)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                // Check if salary already exists for this month
                string checkQuery = @"SELECT COUNT(*) FROM Salaries 
                                    WHERE EmployeeId = @EmployeeId 
                                    AND Month = @Month 
                                    AND Year = @Year";

                using var checkCmd = new MySqlCommand(checkQuery, connection);
                checkCmd.Parameters.AddWithValue("@EmployeeId", salary.EmployeeId);
                checkCmd.Parameters.AddWithValue("@Month", salary.Month);
                checkCmd.Parameters.AddWithValue("@Year", salary.Year);

                int exists = Convert.ToInt32(checkCmd.ExecuteScalar());

                if (exists > 0)
                {
                    return new Response { Success = false, Message = "Salary record already exists for this month" };
                }

                // Calculate net salary
                decimal netSalary = salary.BasicSalary + salary.Allowances - salary.Deductions;

                string query = @"INSERT INTO Salaries (EmployeeId, Month, Year, BasicSalary, 
                               Allowances, Deductions, NetSalary, Status) 
                               VALUES (@EmployeeId, @Month, @Year, @BasicSalary, 
                               @Allowances, @Deductions, @NetSalary, @Status)";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@EmployeeId", salary.EmployeeId);
                cmd.Parameters.AddWithValue("@Month", salary.Month);
                cmd.Parameters.AddWithValue("@Year", salary.Year);
                cmd.Parameters.AddWithValue("@BasicSalary", salary.BasicSalary);
                cmd.Parameters.AddWithValue("@Allowances", salary.Allowances);
                cmd.Parameters.AddWithValue("@Deductions", salary.Deductions);
                cmd.Parameters.AddWithValue("@NetSalary", netSalary);
                cmd.Parameters.AddWithValue("@Status", salary.Status);

                int rows = cmd.ExecuteNonQuery();

                return new Response
                {
                    Success = rows > 0,
                    Message = rows > 0 ? "Salary record added successfully" : "Failed to add salary record"
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Mark Salary as Paid
        public static Response MarkSalaryPaid(int salaryId)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"UPDATE Salaries 
                               SET Status = 'Paid', PaidDate = NOW() 
                               WHERE SalaryId = @SalaryId";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@SalaryId", salaryId);

                int rows = cmd.ExecuteNonQuery();

                return new Response
                {
                    Success = rows > 0,
                    Message = rows > 0 ? "Salary marked as paid" : "Salary record not found"
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Get Salary Report
        public static Response GetSalaryReport(string month = null, int? year = null)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"SELECT 
                                s.SalaryId,
                                s.EmployeeId,
                                u.Username as EmployeeName,
                                s.Month,
                                s.Year,
                                s.BasicSalary,
                                s.Allowances,
                                s.Deductions,
                                s.NetSalary,
                                s.PaidDate,
                                s.Status
                                FROM Salaries s
                                JOIN Users u ON s.EmployeeId = u.UserId
                                WHERE 1=1";

                if (!string.IsNullOrEmpty(month))
                {
                    query += " AND s.Month = @Month";
                }
                if (year.HasValue)
                {
                    query += " AND s.Year = @Year";
                }

                query += " ORDER BY s.Year DESC, s.Month DESC, u.Username";

                using var cmd = new MySqlCommand(query, connection);
                if (!string.IsNullOrEmpty(month))
                    cmd.Parameters.AddWithValue("@Month", month);
                if (year.HasValue)
                    cmd.Parameters.AddWithValue("@Year", year.Value);

                using var reader = cmd.ExecuteReader();

                var salaries = new List<object>();
                decimal totalPaid = 0;
                decimal totalPending = 0;

                while (reader.Read())
                {
                    var salary = new
                    {
                        SalaryId = reader.GetInt32("SalaryId"),
                        EmployeeId = reader.GetInt32("EmployeeId"),
                        EmployeeName = reader.GetString("EmployeeName"),
                        Month = reader.GetString("Month"),
                        Year = reader.GetInt32("Year"),
                        BasicSalary = reader.GetDecimal("BasicSalary"),
                        Allowances = reader.GetDecimal("Allowances"),
                        Deductions = reader.GetDecimal("Deductions"),
                        NetSalary = reader.GetDecimal("NetSalary"),
                        PaidDate = reader.IsDBNull(reader.GetOrdinal("PaidDate")) ?
                                  (DateTime?)null : reader.GetDateTime("PaidDate"),
                        Status = reader.GetString("Status")
                    };

                    if (salary.Status == "Paid")
                        totalPaid += salary.NetSalary;
                    else
                        totalPending += salary.NetSalary;

                    salaries.Add(salary);
                }

                var report = new
                {
                    Salaries = salaries,
                    Summary = new
                    {
                        TotalRecords = salaries.Count,
                        TotalPaid = totalPaid,
                        TotalPending = totalPending,
                        GrandTotal = totalPaid + totalPending
                    }
                };

                return new Response
                {
                    Success = true,
                    Message = $"Salary report generated",
                    Data = JsonSerializer.Serialize(report)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }
    }
}