using System;
using Xunit;

namespace RhythmSort.Api.Tests
{
    public class RhythmSortTests
    {
        private static bool CanUploadTrack(string? role) =>
            string.Equals(role, "Creator", StringComparison.Ordinal) ||
            string.Equals(role, "Admin", StringComparison.Ordinal);

        private static float NormalizeBpm(float bpm)
        {
            if (bpm <= 0f) return 120f;
            while (bpm < 80f) bpm *= 2f;
            while (bpm > 180f) bpm *= 0.5f;
            return MathF.Round(bpm, 1);
        }

        private static string CalculateRank(float accuracyPercent) => accuracyPercent switch
        {
            >= 95f => "S",
            >= 85f => "A",
            >= 70f => "B",
            >= 55f => "C",
            _ => "D"
        };

        [Fact]
        public void CanUploadTrack_GuestRole_ReturnsFalse()
        {
            // Попытка загрузить трек от имени пользователя с ролью Guest
            bool allowed = CanUploadTrack("Guest");

            // Проверка запрета доступа для гостевой роли
            Assert.False(allowed);
        }

        [Theory]
        [InlineData("Creator")]
        [InlineData("Admin")]
        public void CanUploadTrack_PrivilegedRoles_ReturnsTrue(string role)
        {
            // Проверка допуска ролей Creator и Admin к загрузке треков
            Assert.True(CanUploadTrack(role));
        }

        [Fact]
        public void NormalizeBpm_HalfTempoTrack_DoublesIntoPlayableRange()
        {
            // Темп 64 BPM должен удваиваться до игрового диапазона 80–180 BPM
            float normalized = NormalizeBpm(64f);

            Assert.Equal(128f, normalized);
        }

        [Fact]
        public void CalculateRank_HighAccuracy_ReturnsRankS()
        {
            // Точность 96.5% соответствует высшему рангу S
            string rank = CalculateRank(96.5f);

            Assert.Equal("S", rank);
        }
    }
}
