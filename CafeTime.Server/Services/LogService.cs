using CafeTime.Server.Common.DOTs;
using CafeTime.Server.Common.Models;
using MySql.Data.MySqlClient;
using System.Text.Json;

namespace CafeTime.Server.Services
{
    public static class LogService
    {
        public static Response GetLoginHistory(int days = 7)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"SELECT 
                                l.LoginId,
                                l.UserId,
                                l.Username,
                                l.LoginTime,
                                u.Role
                                FROM LoginHistory l
                                JOIN Users u ON l.UserId = u.UserId
                                WHERE l.LoginTime >= DATE_SUB(NOW(), INTERVAL @Days DAY)
                                ORDER BY l.LoginTime DESC";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@Days", days);

                using var reader = cmd.ExecuteReader();

                var history = new List<object>();
                while (reader.Read())
                {
                    history.Add(new
                    {
                        LoginId = reader.GetInt32("LoginId"),
                        UserId = reader.GetInt32("UserId"),
                        Username = reader.GetString("Username"),
                        Role = reader.GetString("Role"),
                        LoginTime = reader.GetDateTime("LoginTime")
                    });
                }

                return new Response
                {
                    Success = true,
                    Message = $"Found {history.Count} login records for last {days} days",
                    Data = JsonSerializer.Serialize(history)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }

        public static Response GetUserLoginHistory(int userId)
        {
            try
            {
                using var connection = DatabaseService.GetConnection();
                connection.Open();

                string query = @"SELECT 
                                LoginId,
                                LoginTime
                                FROM LoginHistory
                                WHERE UserId = @UserId
                                ORDER BY LoginTime DESC
                                LIMIT 50";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@UserId", userId);

                using var reader = cmd.ExecuteReader();

                var history = new List<object>();
                while (reader.Read())
                {
                    history.Add(new
                    {
                        LoginId = reader.GetInt32("LoginId"),
                        LoginTime = reader.GetDateTime("LoginTime")
                    });
                }

                return new Response
                {
                    Success = true,
                    Message = $"Found {history.Count} login records",
                    Data = JsonSerializer.Serialize(history)
                };
            }
            catch (Exception ex)
            {
                return new Response { Success = false, Message = $"Error: {ex.Message}" };
            }
        }
    }
}