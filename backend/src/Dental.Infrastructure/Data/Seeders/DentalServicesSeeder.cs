using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dental.Infrastructure.Data.Seeders;

/// <summary>MOD_MST / F_MST_01: seed danh mục dịch vụ nha khoa và bảng giá ban đầu.</summary>
public static class DentalServicesSeeder
{
    public static async Task SeedAsync(DentalDbContext db, CancellationToken ct = default)
    {
        var adminUser = await db.Users.FirstOrDefaultAsync(u => u.Role.RoleCode == RoleCodes.Admin, ct);
        var adminId = adminUser?.UserId ?? 1;
        var now = DateTime.UtcNow;

        (string Code, string Name, int Duration, decimal Price, string Desc)[] services =
        [
            ("DV001", "Khám và tư vấn tổng quát", 15, 50000m,
                "Khám răng miệng tổng quát, tư vấn phác đồ điều trị và vệ sinh răng miệng"),
            ("DV002", "Cạo vôi răng và đánh bóng (2 hàm)", 30, 200000m,
                "Lấy sạch cao răng mảng bám trên và dưới nướu bằng máy siêu âm, đánh bóng"),
            ("DV003", "Trám răng thẩm mỹ Composite", 30, 350000m,
                "Phục hồi thân răng sâu, mẻ bằng vật liệu thẩm mỹ Composite quang trùng hợp"),
            ("DV004", "Nhổ răng khôn mọc lệch (tiểu phẫu)", 45, 1200000m,
                "Tiểu phẫu nhổ răng khôn (răng số 8) hàm dưới mọc lệch, ngầm"),
            ("DV005", "Điều trị tủy răng hàm nhiều chân", 60, 1500000m,
                "Lấy tủy, tạo hình và trám bít ống tủy răng cối bằng trâm máy và Gutta-percha"),
            ("DV006", "Tẩy trắng răng tại phòng khám bằng Laser", 45, 2000000m,
                "Tẩy trắng răng công nghệ Laser Whitening kết hợp thuốc tẩy trắng cao cấp"),
            ("DV007", "Chụp phim quanh chóp kỹ thuật số (Periapical)", 10, 80000m,
                "Chụp X-quang răng cận chóp kỹ thuật số khảo sát chân răng và cuống răng"),
            ("DV008", "Bọc răng sứ Cercon HT cao cấp", 60, 4500000m,
                "Phục hình răng sứ toàn phần Cercon HT chính hãng độ chịu lực và thẩm mỹ cao"),
            ("DV009", "Chụp phim toàn cảnh Panorama (OPG)", 15, 200000m,
                "Chụp X-quang toàn cảnh hai hàm đánh giá răng ngầm, xương hàm và khớp thái dương hàm"),
            ("DV010", "Chụp phim Cone Beam CT (CBCT)", 20, 500000m,
                "Chụp CT 3D khảo sát thể tích xương hàm, dây thần kinh và ống tủy phức tạp"),
            ("DV011", "Trám răng sữa trẻ em (GIC / Composite)", 20, 250000m,
                "Trám phục hồi răng sữa sâu bằng vật liệu GIC giải phóng fluor hoặc Composite"),
            ("DV012", "Nạo túi nha chu / Điều trị nha chu", 45, 800000m,
                "Làm sạch túi nha chu, xử lý mặt gốc răng và kiểm soát viêm nha chu mạn"),
            ("DV013", "Điều trị viêm nướu và bôi thuốc tại chỗ", 20, 250000m,
                "Sát khuẩn túi nướu, bôi gel kháng viêm và hướng dẫn kiểm soát mảng bám"),
            ("DV014", "Trám lót / che tủy bảo tồn (MTA)", 30, 450000m,
                "Che tủy gián tiếp hoặc trực tiếp bằng vật liệu sinh học MTA bảo tồn tủy sống"),
            ("DV015", "Điều trị tủy răng cửa / răng cối nhỏ", 45, 900000m,
                "Lấy tủy, tạo hình và trám bít ống tủy cho răng 1–2 chân"),
            ("DV016", "Điều trị tủy lại (chữa tủy tái phát)", 75, 2000000m,
                "Tháo vật liệu trám bít cũ, làm sạch lại hệ thống ống tủy và trám bít mới"),
            ("DV017", "Nhổ răng sữa trẻ em", 15, 100000m,
                "Nhổ răng sữa lung lay hoặc đến tuổi thay bằng tê bôi hoặc tê tại chỗ"),
            ("DV018", "Nhổ răng vĩnh viễn thông thường", 25, 400000m,
                "Nhổ răng vĩnh viễn lung lay hoặc hư nặng không thể bảo tồn (không tiểu phẫu)"),
            ("DV019", "Nhổ chân răng còn sót", 30, 500000m,
                "Lấy chân răng gãy hoặc còn sót trong xương ổ răng, khâu cầm máu"),
            ("DV020", "Cắt chóp nạo nang chân răng", 60, 1800000m,
                "Tiểu phẫu cắt bỏ chóp chân răng viêm và nạo sạch tổn thương vùng quanh chóp"),
            ("DV021", "Dán sứ Veneer Emax thẩm mỹ", 60, 6000000m,
                "Mặt dán sứ siêu mỏng Emax bảo tồn mô răng thật, cải thiện hình thể và màu sắc"),
            ("DV022", "Bọc răng sứ Titanium", 45, 2500000m,
                "Phục hình mão răng sứ sườn kim loại Titanium độ bền cao, tương thích sinh học"),
            ("DV023", "Tái tạo cùi răng bằng chốt sợi thủy tinh", 30, 600000m,
                "Gia cố thân răng đã điều trị tủy bằng chốt sợi thủy tinh trước khi bọc sứ"),
            ("DV024", "Cắm trụ Implant đơn lẻ (cơ bản)", 90, 15000000m,
                "Phẫu thuật đặt trụ Implant Titanium thay thế chân răng đã mất"),
            ("DV025", "Phục hình răng sứ trên Implant", 45, 4500000m,
                "Lấy dấu, gắn khớp nối Abutment và mão răng sứ hoàn thiện trên trụ Implant"),
            ("DV026", "Máng tẩy trắng răng tại nhà (2 hàm)", 30, 1200000m,
                "Ép máng tẩy cá nhân hóa 2 hàm kèm thuốc tẩy trắng nồng độ an toàn"),
            ("DV027", "Đánh bóng răng và hướng dẫn vệ sinh chuyên sâu", 20, 150000m,
                "Đánh bóng bề mặt răng, loại bỏ vết ố nhẹ và tư vấn chải răng đúng cách"),
            ("DV028", "Gắn mắc cài chỉnh nha kim loại (trọn gói)", 90, 28000000m,
                "Lập kế hoạch niềng răng, gắn mắc cài kim loại 2 hàm và theo dõi định kỳ"),
            ("DV029", "Hàm duy trì sau chỉnh nha (1 hàm)", 20, 1500000m,
                "Chế tác máng duy trì trong suốt hoặc hàm Hawley cố định kết quả sau niềng"),
            ("DV030", "Phết vecni Fluor phòng sâu răng trẻ em", 15, 200000m,
                "Phủ vecni Fluor giúp tái khoáng men răng và giảm nguy cơ sâu răng sữa"),
            ("DV031", "Điều trị tái khoáng men răng (sâu răng sớm)", 20, 250000m,
                "Xử lý vết sâu trắng giai đoạn đầu không khoan bằng vecni Fluor / Icon tái khoáng men răng người lớn"),
            ("DV032", "Trám răng GIC người lớn (cổ răng / sâu nhẹ)", 25, 280000m,
                "Trám mòn cổ răng hoặc lỗ sâu nhẹ bằng vật liệu xi măng thủy tinh GIC giải phóng fluor"),
            ("DV033", "Trám răng sâu mặt kẽ / nhiều mặt (Composite phức tạp)", 40, 550000m,
                "Phục hồi lỗ sâu liên quan từ 2 mặt răng trở lên hoặc sâu mặt bên/dưới nướu bằng Composite"),
            ("DV034", "Trám thẩm mỹ răng cửa (sâu kẽ / mẻ cạnh cắn)", 40, 650000m,
                "Đắp trám Composite phân lớp màu tự nhiên cho răng cửa bị sâu kẽ hoặc sứt mẻ cạnh cắn"),
            ("DV035", "Đặt thuốc tạm / trám theo dõi sâu ngà sâu", 20, 200000m,
                "Nạo ngà sâu, đặt thuốc giảm nhạy cảm và trám tạm theo dõi đáp ứng tủy trước khi trám kết thúc"),
            ("DV036", "Trám bít hố rãnh phòng ngừa sâu răng người lớn", 20, 220000m,
                "Phủ sealant bảo vệ các hố rãnh sâu trên răng cối lớn người lớn hạn chế đọng thức ăn"),
            ("DV037", "Phục hồi Inlay / Onlay sứ (sâu vỡ lớn)", 60, 3500000m,
                "Chế tác miếng trám đúc sứ Inlay/Onlay dán dính cho răng hàm sâu vỡ lớn cần bảo tồn mô răng thật"),
            ("DV038", "Tháo miếng trám cũ hỏng và trám lại Composite", 35, 450000m,
                "Loại bỏ vật liệu trám cũ hở/sâu tái phát, làm sạch xoang và trám lại bằng Composite mới"),
        ];

        var existingCodes = (await db.DentalServices
                .Select(s => s.Code)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = services.Where(s => !existingCodes.Contains(s.Code)).ToArray();
        if (missing.Length == 0) return;

        db.DentalServices.AddRange(missing.Select(s =>
        {
            var entity = new DentalService
            {
                Code = s.Code,
                Name = s.Name,
                DurationMinutes = s.Duration,
                Description = s.Desc,
                IsActive = true,
                CreatedAt = now,
            };
            entity.AppendPrice(new ServicePrice
            {
                Amount = s.Price,
                EffectiveFrom = now.AddDays(-60),
                CreatedByUserId = adminId,
                CreatedAt = now,
            }, now);
            return entity;
        }));

        await db.SaveChangesAsync(ct);
    }
}
