using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using AnilAndonV2.Data;

namespace AnilAndonV2.Communication
{
    public static class EmailHelper
    {
        /// <summary>
        /// Reads SMTP settings from AppSettings and sends an email with optional
        /// file attachments. Returns false (with errorMessage set) if email is
        /// disabled, not configured, or sending fails - never throws.
        /// Expected AppSettings keys:
        ///   EmailReportsEnabled  ("1"/"0")
        ///   SmtpServer
        ///   SmtpPort             (default 587)
        ///   SmtpUsername
        ///   SmtpPassword
        ///   SmtpFromAddress
        ///   SmtpToAddress        (comma or semicolon separated for multiple recipients)
        ///   SmtpEnableSsl        ("1"/"0", default "1")
        /// </summary>
        public static bool SendReportEmail(string subject, string body, IEnumerable<string> attachmentPaths, out string errorMessage)
        {
            errorMessage = null;

            Dictionary<string, string> settings;
            try
            {
                settings = DatabaseHelper.GetAllSettings();
            }
            catch (Exception ex)
            {
                errorMessage = "Could not read email settings from database: " + ex.Message;
                return false;
            }

            string Get(string key, string fallback = "")
            {
                return settings.ContainsKey(key) && !string.IsNullOrWhiteSpace(settings[key]) ? settings[key] : fallback;
            }

            bool enabled = Get("EmailReportsEnabled", "0") == "1";
            if (!enabled)
            {
                errorMessage = "Email reports are disabled (EmailReportsEnabled = 0 in AppSettings).";
                return false;
            }

            string server = Get("SmtpServer");
            string toAddress = Get("SmtpToAddress");
            string fromAddress = Get("SmtpFromAddress");

            if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(toAddress) || string.IsNullOrWhiteSpace(fromAddress))
            {
                errorMessage = "Email is enabled but SmtpServer / SmtpFromAddress / SmtpToAddress are not fully configured in AppSettings.";
                return false;
            }

            int port;
            if (!int.TryParse(Get("SmtpPort", "587"), out port)) port = 587;

            bool enableSsl = Get("SmtpEnableSsl", "1") == "1";
            string username = Get("SmtpUsername");
            string password = Get("SmtpPassword");

            try
            {
                using (var mail = new MailMessage())
                {
                    mail.From = new MailAddress(fromAddress);

                    foreach (string addr in toAddress.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        mail.To.Add(addr.Trim());
                    }

                    mail.Subject = subject;
                    mail.Body = body;

                    if (attachmentPaths != null)
                    {
                        foreach (string path in attachmentPaths.Where(System.IO.File.Exists))
                        {
                            mail.Attachments.Add(new Attachment(path));
                        }
                    }

                    using (var client = new SmtpClient(server, port))
                    {
                        client.EnableSsl = enableSsl;
                        if (!string.IsNullOrWhiteSpace(username))
                        {
                            client.Credentials = new NetworkCredential(username, password);
                        }

                        client.Send(mail);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = "Failed to send email: " + ex.Message;
                return false;
            }
        }
    }
}
