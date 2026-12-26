using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/banners")]
[Route("api/v1/banners")]
public sealed class BannersController : ControllerBase
{
    private readonly MinioOptions _minio;

    public BannersController(IOptions<MinioOptions> minio) => _minio = minio.Value;

    [HttpGet]
    [AllowAnonymous]
    public ActionResult<ApiResponse<List<BannerItemDto>>> GetActiveBanners()
    {
        var baseUrl = (_minio.PublicEndpoint ?? _minio.Endpoint).TrimEnd('/');
        var bucket = _minio.BannersBucket;
        var banners = new List<BannerItemDto>
        {
            new(
                1,
                "GIỜ VÀNG FLASH SALE",
                "Săn deal cực hot – Đón công nghệ đỉnh cao",
                $"{baseUrl}/{bucket}/banner1.png",
                "/products?sale=true",
                "Săn Deal Flash Sale",
                "FLASH_SALE"),
            new(
                2,
                "LAPTOP & PC CAO CẤP",
                "Hiệu năng vượt trội • Kết nối tương lai",
                $"{baseUrl}/{bucket}/banner2.png",
                "/products?category=laptop",
                "Khám Phá Laptop & PC",
                "LAPTOP_PC"),
            new(
                3,
                "ĐIỆN THOẠI & PHỤ KIỆN TECHORA",
                "Chính hãng 100% • Giao nhanh toàn quốc",
                $"{baseUrl}/{bucket}/banner3.png",
                "/products?category=phone",
                "Xem Điện Thoại",
                "PHONE_ACCESSORY")
        };

        return Ok(ApiResponse<List<BannerItemDto>>.Ok("Lấy danh sách banner thành công", banners));
    }
}
