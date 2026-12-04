using AnilAndonV2.Security;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    public class PasswordHelperTests
    {
        [Fact]
        public void HashAndVerifyPassword_ValidPassword_ReturnsTrue()
        {
            string hash = PasswordHelper.HashPassword("StrongPass@123");
            Assert.StartsWith("PBKDF2:", hash);
            Assert.True(PasswordHelper.VerifyPassword("StrongPass@123", hash));
        }

        [Fact]
        public void VerifyPassword_WrongPassword_ReturnsFalse()
        {
            string hash = PasswordHelper.HashPassword("StrongPass@123");
            Assert.False(PasswordHelper.VerifyPassword("WrongPass", hash));
        }

        [Fact]
        public void VerifyPassword_MalformedOrEmpty_ReturnsFalse()
        {
            Assert.False(PasswordHelper.VerifyPassword("any", ""));
            Assert.False(PasswordHelper.VerifyPassword("any", "not-a-valid-hash"));
        }
    }
}
