// Network/RequestHandler.cs
using CafeTime.Server.Common.DOTs;
using CafeTime.Server.Common.DTOs;
using CafeTime.Server.Common.Models;
using CafeTime.Server.Services;
using System.Text.Json;

namespace CafeTime.Server.Network
{
    public static class RequestHandler
    {
        public static Response HandleRequest(Request request)
        {
            try
            {
                Console.WriteLine($"Handling action: {request.Action}");

                return request.Action switch
                {
                    // Authentication
                    "LOGIN" => HandleJsonDeserialize<LoginRequest>(request.Data, AuthService.Login),

                    // Menu Management
                    "ADD_MENU" => HandleJsonDeserialize<MenuItem>(request.Data, MenuService.AddMenuItem),
                    "GET_MENU" => MenuService.GetMenuItems(),
                    "UPDATE_MENU" => HandleJsonDeserialize<MenuItem>(request.Data, MenuService.UpdateMenuItem),
                    "DELETE_MENU" => HandleIntAction(request.Data, MenuService.DeleteMenuItem),

                    // Order Management
                    "CREATE_ORDER" => HandleJsonDeserialize<Order>(request.Data, OrderService.CreateOrder),
                    "GET_ORDER_TOTAL" => HandleIntAction(request.Data, OrderService.GetOrderTotal),
                    "MARK_ORDER_READY" => HandleIntAction(request.Data, OrderService.MarkOrderAsReady),
                    "GET_ORDERS" => OrderService.GetOrders(), // ADDED THIS

                    // Inventory Management
                    "ADD_INVENTORY" => HandleJsonDeserialize<InventoryItem>(request.Data, InventoryService.AddInventoryItem),
                    "GET_INVENTORY" => InventoryService.GetInventoryItems(),
                    "UPDATE_INVENTORY" => HandleJsonDeserialize<InventoryItem>(request.Data, InventoryService.UpdateInventoryItem),
                    "DELETE_INVENTORY" => HandleIntAction(request.Data, InventoryService.DeleteInventoryItem),

                    // Billing & Payments
                    "GENERATE_BILL" => HandleJsonDeserialize<BillingService.BillRequest>(request.Data, BillingService.GenerateBill),
                    "GET_BILL_DETAILS" => HandleIntAction(request.Data, BillingService.GetBillDetails),
                    "MAKE_PAYMENT" => HandleJsonDeserialize<Payment>(request.Data, BillingService.MakePayment),
                    "GET_PAYMENT_HISTORY" => HandleIntAction(request.Data, BillingService.GetPaymentHistory),

                    // Reports
                    "DAILY_SALES" => ReportService.GetDailySalesReport(),
                    "INVENTORY_REPORT" => ReportService.GetInventoryReport(),
                    "LOW_STOCK_REPORT" => ReportService.GetLowStockReport(),

                    // Login History
                    "GET_LOGIN_HISTORY" => LogService.GetLoginHistory(),

                    // Expense Management
                    "ADD_EXPENSE" => HandleJsonDeserialize<ExpenseService.ExpenseRecord>(request.Data, ExpenseService.AddExpense),
                    "GET_EXPENSES" => ExpenseService.GetExpenses(),

                    // Salary Management
                    "ADD_SALARY" => HandleJsonDeserialize<ExpenseService.SalaryRecord>(request.Data, ExpenseService.AddSalaryRecord),
                    "GET_SALARY_REPORT" => ExpenseService.GetSalaryReport(),
                    "PAY_SALARY" => HandleIntAction(request.Data, ExpenseService.MarkSalaryPaid),

                    // Profit/Loss
                    "PROFIT_LOSS_REPORT" => HandleProfitLossReport(request.Data),
                    "ITEM_PROFIT_REPORT" => ProfitLossService.GetItemWiseProfit(),

                    // Employee Management
                    "ADD_EMPLOYEE" => HandleJsonDeserialize<User>(request.Data, EmployeeService.AddEmployee),
                    "GET_EMPLOYEES" => EmployeeService.GetEmployees(),
                    "GET_EMPLOYEE" => HandleIntAction(request.Data, EmployeeService.GetEmployee),
                    "UPDATE_EMPLOYEE" => HandleJsonDeserialize<User>(request.Data, EmployeeService.UpdateEmployee),
                    "DELETE_EMPLOYEE" => HandleIntAction(request.Data, EmployeeService.DeleteEmployee),
                    "RESET_PASSWORD" => HandleResetPassword(request.Data), // FIXED THIS

                    _ => new Response { Success = false, Message = $"Invalid action: {request.Action}" }
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling request '{request.Action}': {ex.Message}");
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Helper method for JSON deserialization
        private static Response HandleJsonDeserialize<T>(object data, Func<T, Response> serviceMethod)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                T deserializedData;

                if (data is JsonElement jsonElement)
                {
                    deserializedData = jsonElement.Deserialize<T>(options);
                }
                else if (data is string jsonString)
                {
                    deserializedData = JsonSerializer.Deserialize<T>(jsonString, options);
                }
                else
                {
                    // Try to serialize and deserialize
                    string json = JsonSerializer.Serialize(data);
                    deserializedData = JsonSerializer.Deserialize<T>(json, options);
                }

                return serviceMethod(deserializedData);
            }
            catch (JsonException jsonEx)
            {
                return new Response { Success = false, Message = $"Invalid data format: {jsonEx.Message}" };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Helper method for integer actions
        private static Response HandleIntAction(object data, Func<int, Response> serviceMethod)
        {
            try
            {
                int id = GetIntFromData(data);
                return serviceMethod(id);
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        // Fixed: Handle ProfitLossReport with date range
        private static Response HandleProfitLossReport(object data)
        {
            try
            {
                if (data is JsonElement jsonElement)
                {
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

                    // Try to deserialize as dictionary
                    var dict = jsonElement.Deserialize<Dictionary<string, object>>(options);

                    if (dict != null && dict.ContainsKey("FromDate") && dict.ContainsKey("ToDate"))
                    {
                        DateTime fromDate = DateTime.Parse(dict["FromDate"].ToString());
                        DateTime toDate = DateTime.Parse(dict["ToDate"].ToString());

                        return ProfitLossService.GetProfitLossReport(fromDate, toDate);
                    }
                }
                else if (data is string jsonString)
                {
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(jsonString, options);

                    if (dict != null && dict.ContainsKey("FromDate") && dict.ContainsKey("ToDate"))
                    {
                        DateTime fromDate = DateTime.Parse(dict["FromDate"]);
                        DateTime toDate = DateTime.Parse(dict["ToDate"]);

                        return ProfitLossService.GetProfitLossReport(fromDate, toDate);
                    }
                }

                return new Response { Success = false, Message = "Invalid date range format. Expected { FromDate: '...', ToDate: '...' }" };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error parsing date range: {ex.Message}" };
            }
        }

        // Fixed: Handle Reset Password with proper data extraction
        private static Response HandleResetPassword(object data)
        {
            try
            {
                if (data is JsonElement jsonElement)
                {
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

                    // Try to extract from JSON object
                    if (jsonElement.ValueKind == JsonValueKind.Object)
                    {
                        var dict = jsonElement.Deserialize<Dictionary<string, object>>(options);

                        if (dict != null && dict.ContainsKey("UserId") && dict.ContainsKey("NewPassword"))
                        {
                            int userId = Convert.ToInt32(dict["UserId"]);
                            string newPassword = dict["NewPassword"].ToString();

                            // Call service with proper parameters
                            return EmployeeService.ResetPassword(userId, newPassword);
                        }
                    }
                    else if (jsonElement.ValueKind == JsonValueKind.String)
                    {
                        // Handle string format "userId|password"
                        string strData = jsonElement.GetString();
                        var parts = strData.Split('|');

                        if (parts.Length == 2 && int.TryParse(parts[0], out int userId))
                        {
                            string newPassword = parts[1];
                            return EmployeeService.ResetPassword(userId, newPassword);
                        }
                    }
                }
                else if (data is string strData)
                {
                    // Handle string format "userId|password"
                    var parts = strData.Split('|');

                    if (parts.Length == 2 && int.TryParse(parts[0], out int userId))
                    {
                        string newPassword = parts[1];
                        return EmployeeService.ResetPassword(userId, newPassword);
                    }
                }

                return new Response { Success = false, Message = "Invalid password reset format. Expected 'userId|password' or JSON object" };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error resetting password: {ex.Message}" };
            }
        }

        // Improved GetIntFromData method
        private static int GetIntFromData(object data)
        {
            try
            {
                if (data is JsonElement jsonElement)
                {
                    switch (jsonElement.ValueKind)
                    {
                        case JsonValueKind.Number:
                            return jsonElement.GetInt32();
                        case JsonValueKind.String:
                            return int.Parse(jsonElement.GetString());
                        case JsonValueKind.Object:
                            // Look for ID in common property names
                            string[] idPropertyNames = { "id", "Id", "ID", "userId", "UserId", "userid", "menuId", "MenuId", "orderId", "OrderId" };

                            foreach (var propName in idPropertyNames)
                            {
                                if (jsonElement.TryGetProperty(propName, out var idElement))
                                {
                                    return GetIntFromData(idElement);
                                }
                            }
                            throw new ArgumentException("JSON object doesn't contain a recognizable ID property");
                        default:
                            return JsonSerializer.Deserialize<int>(jsonElement.GetRawText());
                    }
                }
                else if (data is string strData)
                {
                    // Try to parse directly
                    if (int.TryParse(strData, out int result))
                    {
                        return result;
                    }

                    // Try to extract from string like "id|otherdata"
                    if (strData.Contains('|'))
                    {
                        var parts = strData.Split('|');
                        if (parts.Length > 0 && int.TryParse(parts[0], out result))
                        {
                            return result;
                        }
                    }

                    throw new ArgumentException($"Cannot parse string as integer: '{strData}'");
                }
                else if (data is int intValue)
                {
                    return intValue;
                }
                else if (data is long longValue)
                {
                    return (int)longValue;
                }

                // Last resort
                return Convert.ToInt32(data);
            }
            catch (Exception ex)
            {
                throw new ArgumentException($"Failed to extract integer from data. Type: {data?.GetType().Name}, Value: '{data}'", ex);
            }
        }
    }
}