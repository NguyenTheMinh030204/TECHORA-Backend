-- ============================================================================
-- TECHORA - Seed thông số kỹ thuật chi tiết chuẩn bán lẻ cho toàn bộ 50 sản phẩm
-- Bảng: product_specs (product_id, group_name, spec_name, spec_value, sort_order)
-- ============================================================================

SET NAMES utf8mb4;
START TRANSACTION;

DELETE FROM product_specs WHERE product_id BETWEEN 1 AND 50;

-- ============================================================================
-- 1. ĐIỆN THOẠI (product_id: 1 -> 15)
-- ============================================================================

-- 1. iPhone 16 Pro Max
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(1, 'Màn hình', 'Công nghệ màn hình', 'LTPO Super Retina XDR OLED, ProMotion 120Hz', 1),
(1, 'Màn hình', 'Kích thước màn hình', '6.9 inch (2868 x 1320 pixels, 460 ppi)', 2),
(1, 'Màn hình', 'Độ sáng tối đa', '2000 nits (ngoài trời), HDR 1600 nits', 3),
(1, 'Màn hình', 'Mặt kính cảm ứng', 'Ceramic Shield thế hệ mới nhất', 4),
(1, 'Camera', 'Camera sau', 'Chính 48MP Fusion (f/1.78, OIS) + Góc siêu rộng 48MP (f/2.2) + Tele 12MP (zoom quang 5x)', 5),
(1, 'Camera', 'Quay video', '4K Dolby Vision 120fps, ProRes, Spatial Video', 6),
(1, 'Camera', 'Camera trước', '12MP TrueDepth (f/1.9), lấy nét tự động', 7),
(1, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A18 Pro (3nm, 6 nhân CPU)', 8),
(1, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 6 nhân hỗ trợ Ray Tracing phần cứng', 9),
(1, 'Vi xử lý & Đồ họa', 'RAM', '8GB', 10),
(1, 'Pin & Sạc', 'Dung lượng pin', '4685 mAh (xem video lên đến 33 giờ)', 11),
(1, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh USB-C 30W+, MagSafe 25W, Qi2 15W', 12),
(1, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung viền Titan cấp 5, mặt lưng kính nhám', 13),
(1, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68 (chống nước sâu 6m trong 30 phút)', 14),
(1, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.3, USB-C 3.2 Gen 2, 1 Nano SIM + 1 eSIM', 15),
(1, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '163 x 77.6 x 8.25 mm | 227g', 16),
(1, 'Thiết kế & Kết nối', 'Hệ điều hành', 'iOS 18', 17);

-- 2. iPhone 16 Pro
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(2, 'Màn hình', 'Công nghệ màn hình', 'LTPO Super Retina XDR OLED, ProMotion 120Hz', 1),
(2, 'Màn hình', 'Kích thước màn hình', '6.3 inch (2622 x 1206 pixels, 460 ppi)', 2),
(2, 'Màn hình', 'Độ sáng tối đa', '2000 nits (ngoài trời), HDR 1600 nits', 3),
(2, 'Màn hình', 'Mặt kính cảm ứng', 'Ceramic Shield thế hệ mới nhất', 4),
(2, 'Camera', 'Camera sau', 'Chính 48MP Fusion (f/1.78, OIS) + Góc siêu rộng 48MP + Tele 12MP (zoom quang 5x)', 5),
(2, 'Camera', 'Quay video', '4K Dolby Vision 120fps, ProRes Log', 6),
(2, 'Camera', 'Camera trước', '12MP TrueDepth (f/1.9)', 7),
(2, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A18 Pro (3nm, 6 nhân CPU)', 8),
(2, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 6 nhân', 9),
(2, 'Vi xử lý & Đồ họa', 'RAM', '8GB', 10),
(2, 'Pin & Sạc', 'Dung lượng pin', '3582 mAh (xem video lên đến 27 giờ)', 11),
(2, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh 30W+, MagSafe 25W, Qi2 15W', 12),
(2, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung viền Titan cấp 5, kính lưng nhám', 13),
(2, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(2, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.3, USB-C 3.2 Gen 2, 1 Nano SIM + 1 eSIM', 15),
(2, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '149.6 x 71.5 x 8.25 mm | 199g', 16),
(2, 'Thiết kế & Kết nối', 'Hệ điều hành', 'iOS 18', 17);

-- 3. iPhone 16 Plus
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(3, 'Màn hình', 'Công nghệ màn hình', 'Super Retina XDR OLED, 60Hz, Dynamic Island', 1),
(3, 'Màn hình', 'Kích thước màn hình', '6.7 inch (2796 x 1290 pixels, 460 ppi)', 2),
(3, 'Màn hình', 'Độ sáng tối đa', '2000 nits (ngoài trời)', 3),
(3, 'Màn hình', 'Mặt kính cảm ứng', 'Ceramic Shield thế hệ mới', 4),
(3, 'Camera', 'Camera sau', 'Chính 48MP Fusion (f/1.6, OIS) + Góc siêu rộng 12MP (f/2.2)', 5),
(3, 'Camera', 'Quay video', '4K Dolby Vision 60fps, Action Mode, Spatial Video', 6),
(3, 'Camera', 'Camera trước', '12MP TrueDepth (f/1.9)', 7),
(3, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A18 (3nm, 6 nhân CPU)', 8),
(3, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 5 nhân', 9),
(3, 'Vi xử lý & Đồ họa', 'RAM', '8GB', 10),
(3, 'Pin & Sạc', 'Dung lượng pin', '4674 mAh (xem video lên đến 27 giờ)', 11),
(3, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh USB-C 20W+, MagSafe 25W, Qi2 15W', 12),
(3, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung nhôm hàng không, mặt lưng kính pha màu', 13),
(3, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(3, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.3, USB-C 2.0, 1 Nano SIM + 1 eSIM', 15),
(3, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '160.9 x 77.8 x 7.8 mm | 199g', 16),
(3, 'Thiết kế & Kết nối', 'Hệ điều hành', 'iOS 18', 17);

-- 4. iPhone 16
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(4, 'Màn hình', 'Công nghệ màn hình', 'Super Retina XDR OLED, 60Hz, Dynamic Island', 1),
(4, 'Màn hình', 'Kích thước màn hình', '6.1 inch (2556 x 1179 pixels, 460 ppi)', 2),
(4, 'Màn hình', 'Độ sáng tối đa', '2000 nits (ngoài trời)', 3),
(4, 'Màn hình', 'Mặt kính cảm ứng', 'Ceramic Shield thế hệ mới', 4),
(4, 'Camera', 'Camera sau', 'Chính 48MP Fusion (f/1.6, OIS) + Góc siêu rộng 12MP (f/2.2)', 5),
(4, 'Camera', 'Quay video', '4K Dolby Vision 60fps, Spatial Video', 6),
(4, 'Camera', 'Camera trước', '12MP TrueDepth (f/1.9)', 7),
(4, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A18 (3nm, 6 nhân CPU)', 8),
(4, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 5 nhân', 9),
(4, 'Vi xử lý & Đồ họa', 'RAM', '8GB', 10),
(4, 'Pin & Sạc', 'Dung lượng pin', '3561 mAh (xem video lên đến 22 giờ)', 11),
(4, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh USB-C 20W+, MagSafe 25W, Qi2 15W', 12),
(4, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung nhôm hàng không, kính lưng pha màu', 13),
(4, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(4, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.3, USB-C 2.0, 1 Nano SIM + 1 eSIM', 15),
(4, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '147.6 x 71.6 x 7.8 mm | 170g', 16),
(4, 'Thiết kế & Kết nối', 'Hệ điều hành', 'iOS 18', 17);

-- 5. iPhone 15 Pro Max
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(5, 'Màn hình', 'Công nghệ màn hình', 'LTPO Super Retina XDR OLED, ProMotion 120Hz', 1),
(5, 'Màn hình', 'Kích thước màn hình', '6.7 inch (2796 x 1290 pixels, 460 ppi)', 2),
(5, 'Màn hình', 'Độ sáng tối đa', '2000 nits (ngoài trời)', 3),
(5, 'Màn hình', 'Mặt kính cảm ứng', 'Ceramic Shield', 4),
(5, 'Camera', 'Camera sau', 'Chính 48MP (f/1.78, OIS) + Góc siêu rộng 12MP + Tele 12MP (zoom quang 5x)', 5),
(5, 'Camera', 'Quay video', '4K 60fps, ProRes Log, ACES', 6),
(5, 'Camera', 'Camera trước', '12MP TrueDepth (f/1.9)', 7),
(5, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A17 Pro (3nm, 6 nhân CPU)', 8),
(5, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 6 nhân hỗ trợ Ray Tracing', 9),
(5, 'Vi xử lý & Đồ họa', 'RAM', '8GB', 10),
(5, 'Pin & Sạc', 'Dung lượng pin', '4441 mAh (xem video lên đến 29 giờ)', 11),
(5, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh USB-C 27W, MagSafe 15W', 12),
(5, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung viền Titan, kính lưng nhám', 13),
(5, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(5, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 6E, Bluetooth 5.3, USB-C 3.2 Gen 2, 1 Nano SIM + 1 eSIM', 15),
(5, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '159.9 x 76.7 x 8.25 mm | 221g', 16),
(5, 'Thiết kế & Kết nối', 'Hệ điều hành', 'iOS 17 (nâng cấp iOS 18)', 17);

-- 6. Samsung Galaxy S25 Ultra 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(6, 'Màn hình', 'Công nghệ màn hình', 'Dynamic LTPO AMOLED 2X, 120Hz thích ứng 1–120Hz', 1),
(6, 'Màn hình', 'Kích thước màn hình', '6.9 inch QHD+ (3120 x 1440 pixels)', 2),
(6, 'Màn hình', 'Độ sáng tối đa', '2600 nits', 3),
(6, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Armor 2 chống phản chiếu', 4),
(6, 'Camera', 'Camera sau', 'Chính 200MP (OIS) + Siêu rộng 50MP + Tele 50MP (5x) + Tele 10MP (3x)', 5),
(6, 'Camera', 'Quay video', '8K 30fps, 4K 120fps, Galaxy Log', 6),
(6, 'Camera', 'Camera trước', '12MP (f/2.2), Dual Pixel PDAF', 7),
(6, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Elite for Galaxy (3nm)', 8),
(6, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 830', 9),
(6, 'Vi xử lý & Đồ họa', 'RAM', '12GB', 10),
(6, 'Pin & Sạc', 'Dung lượng pin', '5000 mAh', 11),
(6, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh có dây 45W, không dây Qi2 15W, chia sẻ pin ngược', 12),
(6, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung Titanium Grade 5, tích hợp bút S Pen', 13),
(6, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(6, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.4, USB-C 3.2, 2 Nano SIM hoặc eSIM', 15),
(6, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '162.8 x 77.6 x 8.2 mm | 218g', 16),
(6, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 15 (One UI 7, Galaxy AI)', 17);

-- 7. Samsung Galaxy S25+ 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(7, 'Màn hình', 'Công nghệ màn hình', 'Dynamic LTPO AMOLED 2X, 120Hz', 1),
(7, 'Màn hình', 'Kích thước màn hình', '6.7 inch QHD+ (3120 x 1440 pixels)', 2),
(7, 'Màn hình', 'Độ sáng tối đa', '2600 nits', 3),
(7, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass Victus 2', 4),
(7, 'Camera', 'Camera sau', 'Chính 50MP (OIS) + Góc siêu rộng 12MP + Tele 10MP (zoom quang 3x)', 5),
(7, 'Camera', 'Quay video', '8K 30fps, 4K 60fps HDR10+', 6),
(7, 'Camera', 'Camera trước', '12MP (f/2.2)', 7),
(7, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Elite for Galaxy (3nm)', 8),
(7, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 830', 9),
(7, 'Vi xử lý & Đồ họa', 'RAM', '12GB', 10),
(7, 'Pin & Sạc', 'Dung lượng pin', '4900 mAh', 11),
(7, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh có dây 45W, không dây 15W', 12),
(7, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung Armor Aluminum, mặt lưng kính Gorilla Victus 2', 13),
(7, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(7, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.4, USB-C 3.2, 2 Nano SIM / eSIM', 15),
(7, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '158.4 x 75.8 x 7.3 mm | 190g', 16),
(7, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 15 (One UI 7)', 17);

-- 8. Samsung Galaxy Z Fold6 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(8, 'Màn hình', 'Màn hình chính (trong)', '7.6 inch Dynamic AMOLED 2X QXGA+ (2160 x 1856), 120Hz', 1),
(8, 'Màn hình', 'Màn hình phụ (ngoài)', '6.3 inch Dynamic AMOLED 2X HD+, 120Hz', 2),
(8, 'Màn hình', 'Độ sáng tối đa', '2600 nits', 3),
(8, 'Màn hình', 'Mặt kính cảm ứng', 'Gorilla Glass Victus 2 (ngoài) & Ultra Thin Glass (trong)', 4),
(8, 'Camera', 'Camera sau', 'Chính 50MP (OIS) + Góc siêu rộng 12MP + Tele 10MP (zoom quang 3x)', 5),
(8, 'Camera', 'Quay video', '8K 30fps, 4K 60fps', 6),
(8, 'Camera', 'Camera trước', '10MP (màn hình ngoài) + 4MP (ẩn dưới màn hình chính)', 7),
(8, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Gen 3 for Galaxy (4nm)', 8),
(8, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 750', 9),
(8, 'Vi xử lý & Đồ họa', 'RAM', '12GB', 10),
(8, 'Pin & Sạc', 'Dung lượng pin', '4400 mAh', 11),
(8, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh 25W, không dây 15W, sạc ngược 4.5W', 12),
(8, 'Thiết kế & Kết nối', 'Chất liệu', 'Bản lề FlexHinge kép, khung Enhanced Armor Aluminum', 13),
(8, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP48', 14),
(8, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 6E, Bluetooth 5.3, USB-C 3.2, 2 Nano SIM / eSIM', 15),
(8, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', 'Mở: 153.5 x 132.6 x 5.6 mm | 239g', 16),
(8, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 14 (One UI 6.1.1, Galaxy AI)', 17);

-- 9. Samsung Galaxy Z Flip6 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(9, 'Màn hình', 'Màn hình chính (trong)', '6.7 inch Dynamic AMOLED 2X FHD+ (2640 x 1080), 120Hz', 1),
(9, 'Màn hình', 'Màn hình phụ (FlexWindow)', '3.4 inch Super AMOLED (720 x 748), 60Hz', 2),
(9, 'Màn hình', 'Độ sáng tối đa', '2600 nits', 3),
(9, 'Màn hình', 'Mặt kính cảm ứng', 'Gorilla Glass Victus 2', 4),
(9, 'Camera', 'Camera sau', 'Chính 50MP (f/1.8, OIS) + Góc siêu rộng 12MP (f/2.2)', 5),
(9, 'Camera', 'Quay video', '4K 60fps, Auto Zoom FlexCam', 6),
(9, 'Camera', 'Camera trước', '10MP (f/2.2)', 7),
(9, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Gen 3 for Galaxy (4nm)', 8),
(9, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 750', 9),
(9, 'Vi xử lý & Đồ họa', 'RAM', '12GB', 10),
(9, 'Pin & Sạc', 'Dung lượng pin', '4000 mAh', 11),
(9, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh 25W, không dây 15W', 12),
(9, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung Armor Aluminum cải tiến, kính lưng nhám', 13),
(9, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP48', 14),
(9, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 6E, Bluetooth 5.3, USB-C 3.2, 1 Nano SIM + 1 eSIM', 15),
(9, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', 'Mở: 165.1 x 71.9 x 6.9 mm | 187g', 16),
(9, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 14 (One UI 6.1.1)', 17);

-- 10. Samsung Galaxy A55 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(10, 'Màn hình', 'Công nghệ màn hình', 'Super AMOLED, 120Hz, HDR10+', 1),
(10, 'Màn hình', 'Kích thước màn hình', '6.6 inch FHD+ (2340 x 1080 pixels)', 2),
(10, 'Màn hình', 'Độ sáng tối đa', '1000 nits (HBM)', 3),
(10, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass Victus+', 4),
(10, 'Camera', 'Camera sau', 'Chính 50MP (OIS) + Góc siêu rộng 12MP + Macro 5MP', 5),
(10, 'Camera', 'Quay video', '4K 30fps, chống rung VDIS + OIS', 6),
(10, 'Camera', 'Camera trước', '32MP (f/2.2)', 7),
(10, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Exynos 1480 (4nm, 8 nhân)', 8),
(10, 'Vi xử lý & Đồ họa', 'GPU', 'Xclipse 530 (kiến trúc AMD RDNA 2)', 9),
(10, 'Vi xử lý & Đồ họa', 'RAM', '8GB / 12GB', 10),
(10, 'Pin & Sạc', 'Dung lượng pin', '5000 mAh', 11),
(10, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh 25W', 12),
(10, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung kim loại phay xước, 2 mặt kính Gorilla', 13),
(10, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP67', 14),
(10, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 6, Bluetooth 5.3, 2 Nano SIM (hoặc 1 SIM + thẻ microSD)', 15),
(10, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '161.1 x 77.4 x 8.2 mm | 213g', 16),
(10, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 14 (One UI 6.1)', 17);

-- 11. Xiaomi 15 Ultra 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(11, 'Màn hình', 'Công nghệ màn hình', 'LTPO AMOLED, 120Hz, Dolby Vision, HDR10+', 1),
(11, 'Màn hình', 'Kích thước màn hình', '6.73 inch WQHD+ (3200 x 1440 pixels)', 2),
(11, 'Màn hình', 'Độ sáng tối đa', '3200 nits', 3),
(11, 'Màn hình', 'Mặt kính cảm ứng', 'Xiaomi Shield Glass 2.0', 4),
(11, 'Camera', 'Camera sau', 'Leica Summilux: Chính 50MP cảm biến 1 inch (LYT-900) + Periscope 200MP (4.3x) + Tele 50MP + Siêu rộng 50MP', 5),
(11, 'Camera', 'Quay video', '8K 30fps, 4K 120fps Dolby Vision, 10-bit Log', 6),
(11, 'Camera', 'Camera trước', '32MP (f/2.0)', 7),
(11, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Elite (3nm)', 8),
(11, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 830', 9),
(11, 'Vi xử lý & Đồ họa', 'RAM', '16GB LPDDR5X', 10),
(11, 'Pin & Sạc', 'Dung lượng pin', '5410 mAh (Silicon-Carbon)', 11),
(11, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh HyperCharge 90W, sạc không dây 80W', 12),
(11, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung hợp kim nhôm CNC, lưng da sinh học / sợi thủy tinh', 13),
(11, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(11, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 6.0, USB-C 3.2 Gen 2, 2 Nano SIM', 15),
(11, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '161.3 x 75.3 x 9.35 mm | 226g', 16),
(11, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 15 (Xiaomi HyperOS 2)', 17);

-- 12. Xiaomi 14T Pro 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(12, 'Màn hình', 'Công nghệ màn hình', 'AMOLED AI 144Hz, Dolby Vision, HDR10+', 1),
(12, 'Màn hình', 'Kích thước màn hình', '6.67 inch 1.5K (2712 x 1220 pixels)', 2),
(12, 'Màn hình', 'Độ sáng tối đa', '4000 nits', 3),
(12, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass 5', 4),
(12, 'Camera', 'Camera sau', 'Leica Summilux: Chính 50MP Light Fusion 900 (OIS) + Tele 50MP (2.6x) + Siêu rộng 12MP', 5),
(12, 'Camera', 'Quay video', '8K 30fps, 4K 60fps 10-bit Log', 6),
(12, 'Camera', 'Camera trước', '32MP (f/2.0)', 7),
(12, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'MediaTek Dimensity 9300+ (4nm)', 8),
(12, 'Vi xử lý & Đồ họa', 'GPU', 'Immortalis-G720 MC12', 9),
(12, 'Vi xử lý & Đồ họa', 'RAM', '12GB LPDDR5X', 10),
(12, 'Pin & Sạc', 'Dung lượng pin', '5000 mAh', 11),
(12, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc siêu nhanh 120W (đầy 100% trong 19 phút), không dây 50W', 12),
(12, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung hợp kim nhôm 6M13, mặt lưng kính cong 3D', 13),
(12, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(12, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.4, NFC, 2 Nano SIM / eSIM', 15),
(12, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '160.4 x 75.1 x 8.39 mm | 209g', 16),
(12, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Xiaomi HyperOS (Android 14)', 17);

-- 13. Xiaomi Redmi Note 14 Pro 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(13, 'Màn hình', 'Công nghệ màn hình', 'CrystalRes AMOLED cong 120Hz, Dolby Vision', 1),
(13, 'Màn hình', 'Kích thước màn hình', '6.67 inch 1.5K (2712 x 1220 pixels)', 2),
(13, 'Màn hình', 'Độ sáng tối đa', '3000 nits', 3),
(13, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass Victus 2', 4),
(13, 'Camera', 'Camera sau', 'Chính 200MP AI (OIS) + Góc siêu rộng 8MP + Macro 2MP', 5),
(13, 'Camera', 'Quay video', '4K 30fps, 1080p 60fps', 6),
(13, 'Camera', 'Camera trước', '20MP (f/2.2)', 7),
(13, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'MediaTek Dimensity 7300-Ultra (4nm)', 8),
(13, 'Vi xử lý & Đồ họa', 'GPU', 'Mali-G615 MC2', 9),
(13, 'Vi xử lý & Đồ họa', 'RAM', '8GB / 12GB', 10),
(13, 'Pin & Sạc', 'Dung lượng pin', '5110 mAh', 11),
(13, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh Turbo 45W', 12),
(13, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung nhựa gia cường nhôm, lưng kính / da Vegan', 13),
(13, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(13, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 6, Bluetooth 5.4, Hồng ngoại IR, 2 Nano SIM / eSIM', 15),
(13, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '162.3 x 74.4 x 8.4 mm | 190g', 16),
(13, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Xiaomi HyperOS (Android 14)', 17);

-- 14. OPPO Find X8 Pro 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(14, 'Màn hình', 'Công nghệ màn hình', 'LTPO AMOLED cong nhẹ 4 cạnh, 120Hz, Dolby Vision', 1),
(14, 'Màn hình', 'Kích thước màn hình', '6.78 inch 1.5K (2780 x 1264 pixels)', 2),
(14, 'Màn hình', 'Độ sáng tối đa', '4500 nits (HDR)', 3),
(14, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass 7i', 4),
(14, 'Camera', 'Camera sau', 'Hệ thống Hasselblad 4 camera 50MP: Chính LYT-808 + Siêu rộng + Tele kép 3x & 6x', 5),
(14, 'Camera', 'Quay video', '4K 60fps Dolby Vision HDR', 6),
(14, 'Camera', 'Camera trước', '32MP (f/2.4)', 7),
(14, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'MediaTek Dimensity 9400 (3nm)', 8),
(14, 'Vi xử lý & Đồ họa', 'GPU', 'Immortalis-G925 MC12', 9),
(14, 'Vi xử lý & Đồ họa', 'RAM', '16GB LPDDR5X', 10),
(14, 'Pin & Sạc', 'Dung lượng pin', '5910 mAh (Silicon-Carbon)', 11),
(14, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh SUPERVOOC 80W, AIRVOOC không dây 50W', 12),
(14, 'Thiết kế & Kết nối', 'Chất liệu', 'Khung hợp kim nhôm, nút chụp ảnh nhanh Quick Button', 13),
(14, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68 & IP69 (chịu tia nước áp lực cao)', 14),
(14, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.4, USB-C 3.2 Gen 1, 2 Nano SIM / eSIM', 15),
(14, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '162.3 x 76.7 x 8.24 mm | 215g', 16),
(14, 'Thiết kế & Kết nối', 'Hệ điều hành', 'ColorOS 15 (Android 15)', 17);

-- 15. ASUS ROG Phone 9 Pro 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(15, 'Màn hình', 'Công nghệ màn hình', 'LTPO Flexible AMOLED, 185Hz Game Genie, HDR10+', 1),
(15, 'Màn hình', 'Kích thước màn hình', '6.78 inch FHD+ (2400 x 1080 pixels)', 2),
(15, 'Màn hình', 'Độ sáng tối đa', '2500 nits', 3),
(15, 'Màn hình', 'Mặt kính cảm ứng', 'Corning Gorilla Glass Victus 2', 4),
(15, 'Camera', 'Camera sau', 'Chính 50MP Sony Lytia 700 (chống rung Gimbal 6 trục) + Siêu rộng 13MP + Tele 32MP (3x)', 5),
(15, 'Camera', 'Quay video', '8K 30fps, 4K 60fps HDR10+', 6),
(15, 'Camera', 'Camera trước', '32MP RGBW', 7),
(15, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 8 Elite (3nm)', 8),
(15, 'Vi xử lý & Đồ họa', 'GPU', 'Adreno 830 + Tản nhiệt GameCool 9', 9),
(15, 'Vi xử lý & Đồ họa', 'RAM', '16GB / 24GB LPDDR5X', 10),
(15, 'Pin & Sạc', 'Dung lượng pin', '5800 mAh (pin kép tối ưu tản nhiệt)', 11),
(15, 'Pin & Sạc', 'Công nghệ sạc', 'Sạc nhanh HyperCharge 65W, không dây 15W, 2 cổng USB-C', 12),
(15, 'Thiết kế & Kết nối', 'Tính năng Gaming', 'Nút cảm ứng AirTrigger siêu âm, màn hình LED AniMe Vision 648 điểm', 13),
(15, 'Thiết kế & Kết nối', 'Kháng nước / bụi', 'IP68', 14),
(15, 'Thiết kế & Kết nối', 'Kết nối & SIM', '5G, Wi-Fi 7, Bluetooth 5.4, Jack 3.5mm Hi-Res, 2 Nano SIM', 15),
(15, 'Thiết kế & Kết nối', 'Kích thước & Trọng lượng', '163.8 x 76.8 x 8.9 mm | 227g', 16),
(15, 'Thiết kế & Kết nối', 'Hệ điều hành', 'Android 15 (ROG UI)', 17);

-- ============================================================================
-- 2. LAPTOP & MACBOOK (product_id: 16 -> 27)
-- ============================================================================

-- 16. MacBook Air 13 inch M4
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(16, 'Vi xử lý & Đồ họa', 'CPU', 'Apple M4 10 nhân (4 nhân hiệu năng + 6 nhân tiết kiệm điện)', 1),
(16, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 8 nhân / 10 nhân, Neural Engine 16 nhân', 2),
(16, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB Unified Memory (băng thông 120GB/s)', 3),
(16, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '256GB / 512GB NVMe tốc độ cao', 4),
(16, 'Màn hình', 'Kích thước & Tấm nền', '13.6 inch Liquid Retina IPS, True Tone', 5),
(16, 'Màn hình', 'Độ phân giải & Màu sắc', '2560 x 1664 pixels, 500 nits, 1 tỷ màu, dải màu P3', 6),
(16, 'Pin & Cổng kết nối', 'Pin & Sạc', 'Pin 53.8Wh (lên đến 18 giờ), sạc MagSafe 3', 7),
(16, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '2x Thunderbolt 4 (USB-C), 1x MagSafe 3, Jack tai nghe 3.5mm', 8),
(16, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E (802.11ax), Bluetooth 5.3', 9),
(16, 'Thiết kế & Trọng lượng', 'Webcam & Âm thanh', 'Camera 12MP Center Stage, 4 loa Spatial Audio, 3 micro', 10),
(16, 'Thiết kế & Trọng lượng', 'Chất liệu & Kích thước', 'Nhôm nguyên khối tái chế 100% | 30.41 x 21.5 x 1.13 cm', 11),
(16, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.24 kg | macOS Sequoia (Apple Intelligence)', 12);

-- 17. MacBook Air 15 inch M3
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(17, 'Vi xử lý & Đồ họa', 'CPU', 'Apple M3 8 nhân (4 nhân hiệu năng + 4 nhân tiết kiệm điện)', 1),
(17, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 10 nhân hỗ trợ Ray Tracing, Neural Engine 16 nhân', 2),
(17, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB Unified Memory', 3),
(17, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '256GB / 512GB SSD', 4),
(17, 'Màn hình', 'Kích thước & Tấm nền', '15.3 inch Liquid Retina IPS, True Tone', 5),
(17, 'Màn hình', 'Độ phân giải & Màu sắc', '2880 x 1864 pixels, 500 nits, 1 tỷ màu, dải màu P3', 6),
(17, 'Pin & Cổng kết nối', 'Pin & Sạc', 'Pin 66.5Wh (lên đến 18 giờ), sạc MagSafe 3 35W Dual USB-C', 7),
(17, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '2x Thunderbolt / USB 4, 1x MagSafe 3, Jack 3.5mm', 8),
(17, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(17, 'Thiết kế & Trọng lượng', 'Webcam & Âm thanh', 'FaceTime HD 1080p, 6 loa hỗ trợ Spatial Audio & Dolby Atmos', 10),
(17, 'Thiết kế & Trọng lượng', 'Chất liệu & Kích thước', 'Nhôm nguyên khối | 34.04 x 23.76 x 1.15 cm', 11),
(17, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.51 kg | macOS Sonoma / Sequoia', 12);

-- 18. MacBook Pro 14 inch M4 Pro
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(18, 'Vi xử lý & Đồ họa', 'CPU', 'Apple M4 Pro 12 nhân / 14 nhân', 1),
(18, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 16 nhân / 20 nhân, băng thông 273GB/s', 2),
(18, 'Bộ nhớ & Lưu trữ', 'RAM', '24GB Unified Memory (hỗ trợ nâng cấp 48GB)', 3),
(18, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB / 1TB NVMe PCIe', 4),
(18, 'Màn hình', 'Kích thước & Tấm nền', '14.2 inch Liquid Retina XDR Mini-LED, ProMotion 120Hz', 5),
(18, 'Màn hình', 'Độ phân giải & Màu sắc', '3024 x 1964 pixels, SDR 1000 nits / HDR 1600 nits, P3', 6),
(18, 'Pin & Cổng kết nối', 'Pin & Sạc', 'Pin 72.4Wh (lên đến 22 giờ), sạc nhanh USB-C 70W/96W', 7),
(18, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '3x Thunderbolt 5, HDMI 2.1, Khe thẻ SDXC, MagSafe 3, Jack 3.5mm', 8),
(18, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(18, 'Thiết kế & Trọng lượng', 'Webcam & Âm thanh', 'Camera 12MP Center Stage, 6 loa Force-cancelling woofers', 10),
(18, 'Thiết kế & Trọng lượng', 'Chất liệu & Kích thước', 'Nhôm nguyên khối | 31.26 x 22.12 x 1.55 cm', 11),
(18, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.60 kg | macOS Sequoia', 12);

-- 19. ASUS ROG Strix G16 RTX 4060
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(19, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core i7-13650HX (14 nhân, 20 luồng, tối đa 4.9GHz)', 1),
(19, 'Vi xử lý & Đồ họa', 'GPU', 'NVIDIA GeForce RTX 4060 8GB GDDR6 (140W TGP, MUX Switch)', 2),
(19, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR5-4800MHz (2 khe, nâng cấp tối đa 32GB)', 3),
(19, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB / 1TB PCIe 4.0 NVMe M.2 (còn 1 khe trống)', 4),
(19, 'Màn hình', 'Kích thước & Tấm nền', '16 inch FHD+ (1920 x 1200, 16:10) IPS-level chống chói', 5),
(19, 'Màn hình', 'Tần số quét & Màu sắc', '165Hz, 7ms, G-Sync, 100% sRGB, Dolby Vision', 6),
(19, 'Pin & Cổng kết nối', 'Pin & Sạc', '90Wh 4-cell, Adapter 280W (sạc nhanh 50% trong 30 phút)', 7),
(19, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x Thunderbolt 4, 1x USB-C 3.2 Gen 2 (PD/DP), 2x USB-A 3.2, HDMI 2.1, RJ45 LAN', 8),
(19, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(19, 'Thiết kế & Trọng lượng', 'Tản nhiệt & Bàn phím', 'Keo tản nhiệt kim loại lỏng ROG Tri-Fan, phím RGB 4 vùng', 10),
(19, 'Thiết kế & Trọng lượng', 'Kích thước', '35.4 x 26.4 x 2.26 ~ 3.04 cm', 11),
(19, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '2.50 kg | Windows 11 Home', 12);

-- 20. ASUS TUF Gaming A15 RTX 4050
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(20, 'Vi xử lý & Đồ họa', 'CPU', 'AMD Ryzen 7 7435HS / 7735HS (8 nhân, 16 luồng)', 1),
(20, 'Vi xử lý & Đồ họa', 'GPU', 'NVIDIA GeForce RTX 4050 6GB GDDR6 (140W TGP, MUX Switch)', 2),
(20, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR5-4800MHz (2 khe SO-DIMM)', 3),
(20, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB PCIe 4.0 NVMe M.2 (2 khe M.2)', 4),
(20, 'Màn hình', 'Kích thước & Tấm nền', '15.6 inch FHD (1920 x 1080) IPS chống chói', 5),
(20, 'Màn hình', 'Tần số quét & Màu sắc', '144Hz, G-Sync, 100% sRGB', 6),
(20, 'Pin & Cổng kết nối', 'Pin & Sạc', '90Wh 4-cell, Adapter 240W', 7),
(20, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x USB-C 3.2 Gen 2 (DP/PD), 1x USB4 / USB-C, 2x USB-A 3.2, HDMI 2.1, LAN RJ45', 8),
(20, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6, Bluetooth 5.3', 9),
(20, 'Thiết kế & Trọng lượng', 'Độ bền & Bàn phím', 'Chuẩn quân đội MIL-STD-810H, phím RGB 1 vùng', 10),
(20, 'Thiết kế & Trọng lượng', 'Kích thước', '35.4 x 25.1 x 2.24 ~ 2.49 cm', 11),
(20, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '2.20 kg | Windows 11 Home', 12);

-- 21. Lenovo Legion Slim 5 16ARP9
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(21, 'Vi xử lý & Đồ họa', 'CPU', 'AMD Ryzen 7 7435HS (8 nhân, 16 luồng, tối đa 4.5GHz)', 1),
(21, 'Vi xử lý & Đồ họa', 'GPU', 'NVIDIA GeForce RTX 4060 8GB GDDR6 (140W TGP)', 2),
(21, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR5-4800MHz (2 khe, tối đa 64GB)', 3),
(21, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB / 1TB SSD M.2 PCIe 4.0x4', 4),
(21, 'Màn hình', 'Kích thước & Tấm nền', '16 inch WQXGA (2560 x 1600, 16:10) IPS 350 nits', 5),
(21, 'Màn hình', 'Tần số quét & Màu sắc', '165Hz, 100% sRGB, G-Sync, Low Blue Light', 6),
(21, 'Pin & Cổng kết nối', 'Pin & Sạc', '80Wh, sạc Super Rapid Charge 230W', 7),
(21, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '2x USB-C 3.2 Gen 2 (DP 1.4 / PD 140W), 2x USB-A 3.2, HDMI 2.1, SD Card, RJ45', 8),
(21, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(21, 'Thiết kế & Trọng lượng', 'Chất liệu & Tản nhiệt', 'Nắp nhôm Anodized, tản nhiệt Legion ColdFront 5.0', 10),
(21, 'Thiết kế & Trọng lượng', 'Kích thước', '35.97 x 26.05 x 1.99 ~ 2.52 cm', 11),
(21, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '2.30 kg | Windows 11 Home', 12);

-- 22. Acer Nitro V 15 ANV15
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(22, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core i5-13420H (8 nhân, 12 luồng, tối đa 4.6GHz)', 1),
(22, 'Vi xử lý & Đồ họa', 'GPU', 'NVIDIA GeForce RTX 4050 6GB GDDR6 (75W)', 2),
(22, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR5-5200MHz (2 khe, tối đa 32GB)', 3),
(22, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB PCIe NVMe SSD (hỗ trợ 2 khe M.2)', 4),
(22, 'Màn hình', 'Kích thước & Tấm nền', '15.6 inch FHD (1920 x 1080) IPS Acer ComfyView', 5),
(22, 'Màn hình', 'Tần số quét & Màu sắc', '144Hz, độ sáng 250 nits', 6),
(22, 'Pin & Cổng kết nối', 'Pin & Sạc', '57Wh 4-cell, Adapter 135W', 7),
(22, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x Thunderbolt 4 (USB-C), 3x USB-A 3.2 Gen 1, HDMI 2.1, LAN RJ45, Jack 3.5mm', 8),
(22, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6, Bluetooth 5.1', 9),
(22, 'Thiết kế & Trọng lượng', 'Tản nhiệt & Âm thanh', 'Quạt kép hút gió đối lưu, âm thanh DTS:X Ultra', 10),
(22, 'Thiết kế & Trọng lượng', 'Kích thước', '36.23 x 23.98 x 2.35 cm', 11),
(22, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '2.10 kg | Windows 11 Home', 12);

-- 23. MSI Katana 15 B13VFK
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(23, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core i7-13620H (10 nhân, 16 luồng, tối đa 4.9GHz)', 1),
(23, 'Vi xử lý & Đồ họa', 'GPU', 'NVIDIA GeForce RTX 4060 8GB GDDR6 (105W, MUX Switch)', 2),
(23, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR5-5200MHz (2 khe, tối đa 64GB)', 3),
(23, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '1TB NVMe PCIe Gen4x4 (2 khe M.2)', 4),
(23, 'Màn hình', 'Kích thước & Tấm nền', '15.6 inch FHD (1920 x 1080) IPS-level', 5),
(23, 'Màn hình', 'Tần số quét & Màu sắc', '144Hz', 6),
(23, 'Pin & Cổng kết nối', 'Pin & Sạc', '53.5Wh 3-cell, Adapter 200W', 7),
(23, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x USB-C 3.2 Gen 1 (DP), 2x USB-A 3.2, 1x USB-A 2.0, HDMI 2.1, RJ45 LAN', 8),
(23, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(23, 'Thiết kế & Trọng lượng', 'Tản nhiệt & Bàn phím', 'Cooler Boost 5 (6 ống đồng), bàn phím RGB 4 vùng', 10),
(23, 'Thiết kế & Trọng lượng', 'Kích thước', '35.9 x 25.9 x 2.49 cm', 11),
(23, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '2.25 kg | Windows 11 Home', 12);

-- 24. Dell Inspiron 15 3530
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(24, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core i5-1335U / i7-1355U (10 nhân, 12 luồng)', 1),
(24, 'Vi xử lý & Đồ họa', 'GPU', 'Intel Iris Xe Graphics tích hợp', 2),
(24, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR4-3200MHz (2 khe SO-DIMM)', 3),
(24, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB M.2 PCIe NVMe SSD', 4),
(24, 'Màn hình', 'Kích thước & Tấm nền', '15.6 inch FHD (1920 x 1080) WVA chống chói, viền mỏng', 5),
(24, 'Màn hình', 'Tần số quét & Màu sắc', '120Hz, độ sáng 250 nits', 6),
(24, 'Pin & Cổng kết nối', 'Pin & Sạc', '41Wh / 54Wh ExpressCharge (sạc 80% trong 60 phút)', 7),
(24, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x USB-C 3.2 Gen 1, 1x USB-A 3.2, 1x USB-A 2.0, HDMI 1.4, Đầu đọc thẻ SD', 8),
(24, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6, Bluetooth 5.3', 9),
(24, 'Thiết kế & Trọng lượng', 'Bàn phím & Webcam', 'Bàn phím Full-size có phím số, Webcam HD 720p', 10),
(24, 'Thiết kế & Trọng lượng', 'Kích thước', '35.85 x 23.56 x 1.69 ~ 1.89 cm', 11),
(24, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.65 kg | Windows 11 Home + Office Home & Student', 12);

-- 25. HP Pavilion 15 eg3093TU
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(25, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core i5-1335U (10 nhân, 12 luồng, tối đa 4.6GHz)', 1),
(25, 'Vi xử lý & Đồ họa', 'GPU', 'Intel Iris Xe Graphics', 2),
(25, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB DDR4-3200MHz (2 x 8GB)', 3),
(25, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB PCIe NVMe M.2 SSD', 4),
(25, 'Màn hình', 'Kích thước & Tấm nền', '15.6 inch FHD (1920 x 1080) IPS BrightView / Anti-glare', 5),
(25, 'Màn hình', 'Tần số quét & Màu sắc', '60Hz, độ sáng 250 nits, 45% NTSC', 6),
(25, 'Pin & Cổng kết nối', 'Pin & Sạc', '41Wh 3-cell, hỗ trợ HP Fast Charge', 7),
(25, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '1x USB-C 3.2 Gen 2 (PD/DP), 2x USB-A 3.2 Gen 1, HDMI 2.1, Jack 3.5mm', 8),
(25, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6, Bluetooth 5.3', 9),
(25, 'Thiết kế & Trọng lượng', 'Chất liệu & Âm thanh', 'Vỏ kim loại nhám, loa kép B&O Audio, bàn phím Full-size', 10),
(25, 'Thiết kế & Trọng lượng', 'Kích thước', '36.02 x 23.4 x 1.79 cm', 11),
(25, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.74 kg | Windows 11 Home', 12);

-- 26. ASUS Zenbook 14 OLED UX3405
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(26, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core Ultra 7 155H (16 nhân, 22 luồng, tích hợp Intel AI Boost NPU)', 1),
(26, 'Vi xử lý & Đồ họa', 'GPU', 'Intel Arc Graphics tích hợp', 2),
(26, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB / 32GB LPDDR5X on-board', 3),
(26, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '512GB / 1TB M.2 NVMe PCIe 4.0', 4),
(26, 'Màn hình', 'Kích thước & Tấm nền', '14 inch 3K ASUS Lumina OLED (2880 x 1800, 16:10)', 5),
(26, 'Màn hình', 'Tần số quét & Màu sắc', '120Hz, 0.2ms, 100% DCI-P3, Pantone Validated, 600 nits HDR', 6),
(26, 'Pin & Cổng kết nối', 'Pin & Sạc', '75Wh (lên đến 15 giờ), sạc USB-C 65W', 7),
(26, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '2x Thunderbolt 4 (USB-C), 1x USB-A 3.2 Gen 1, HDMI 2.1, Jack 3.5mm', 8),
(26, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(26, 'Thiết kế & Trọng lượng', 'Chất liệu & Âm thanh', 'Vỏ hợp kim nhôm siêu mỏng chuẩn MIL-STD-810H, loa Harman Kardon', 10),
(26, 'Thiết kế & Trọng lượng', 'Kích thước', '31.24 x 22.01 x 1.49 cm', 11),
(26, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.20 kg | Windows 11 Home', 12);

-- 27. Lenovo ThinkPad X1 Carbon Gen 12
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(27, 'Vi xử lý & Đồ họa', 'CPU', 'Intel Core Ultra 7 155U / 155H (tích hợp Intel AI Boost NPU)', 1),
(27, 'Vi xử lý & Đồ họa', 'GPU', 'Intel Graphics / Intel Arc Graphics', 2),
(27, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB / 32GB LPDDR5x-6400MHz', 3),
(27, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '1TB SSD M.2 2280 PCIe 4.0x4 Opal 2.0', 4),
(27, 'Màn hình', 'Kích thước & Tấm nền', '14 inch 2.8K OLED (2880 x 1800, 16:10) chống chói Anti-Reflection', 5),
(27, 'Màn hình', 'Tần số quét & Màu sắc', '120Hz, 400 nits, 100% DCI-P3, DisplayHDR True Black 500', 6),
(27, 'Pin & Cổng kết nối', 'Pin & Sạc', '57Wh, sạc nhanh Rapid Charge USB-C 65W', 7),
(27, 'Pin & Cổng kết nối', 'Cổng giao tiếp', '2x Thunderbolt 4 (USB4), 2x USB-A 3.2 Gen 1, HDMI 2.1, Jack 3.5mm', 8),
(27, 'Pin & Cổng kết nối', 'Kết nối không dây', 'Wi-Fi 6E, Bluetooth 5.3', 9),
(27, 'Thiết kế & Trọng lượng', 'Bảo mật & Độ bền', 'Sợi Carbon + Magie chuẩn MIL-STD-810H, Vân tay, IR Face ID, ThinkShutter', 10),
(27, 'Thiết kế & Trọng lượng', 'Kích thước', '31.28 x 21.47 x 1.49 cm', 11),
(27, 'Thiết kế & Trọng lượng', 'Trọng lượng & OS', '1.09 kg | Windows 11 Pro', 12);

-- ============================================================================
-- 3. TABLET / IPAD (product_id: 28 -> 33)
-- ============================================================================

-- 28. iPad Air 6 M2 11 inch WiFi
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(28, 'Màn hình', 'Công nghệ màn hình', 'Liquid Retina IPS LCD, True Tone, lớp phủ chống chói', 1),
(28, 'Màn hình', 'Kích thước màn hình', '11 inch (2360 x 1640 pixels, 264 ppi)', 2),
(28, 'Màn hình', 'Độ sáng & Màu sắc', '500 nits, dải màu rộng P3', 3),
(28, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple M2 8 nhân (4 hiệu năng + 4 tiết kiệm điện)', 4),
(28, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'GPU 9 nhân, Neural Engine 16 nhân | RAM 8GB', 5),
(28, 'Camera & Âm thanh', 'Camera sau', '12MP Wide (f/1.8), quay video 4K 60fps', 6),
(28, 'Camera & Âm thanh', 'Camera trước', '12MP Ultra Wide đặt cạnh ngang (Center Stage)', 7),
(28, 'Camera & Âm thanh', 'Âm thanh', 'Loa Stereo 2 chiều nằm ngang, 2 micro', 8),
(28, 'Pin & Kết nối', 'Pin & Sạc', '28.93Wh (lướt web 10 giờ), cổng USB-C (10Gbps)', 9),
(28, 'Pin & Kết nối', 'Phụ kiện & Kết nối', 'Hỗ trợ Apple Pencil Pro, Magic Keyboard | Wi-Fi 6E, BT 5.3', 10),
(28, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '247.6 x 178.5 x 6.1 mm | 462g', 11),
(28, 'Pin & Kết nối', 'Hệ điều hành', 'iPadOS 17 / 18', 12);

-- 29. iPad Pro M4 11 inch OLED
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(29, 'Màn hình', 'Công nghệ màn hình', 'Ultra Retina XDR Tandem OLED, ProMotion 10–120Hz', 1),
(29, 'Màn hình', 'Kích thước màn hình', '11 inch (2420 x 1668 pixels, 264 ppi)', 2),
(29, 'Màn hình', 'Độ sáng & Màu sắc', '1000 nits toàn màn hình (1600 nits HDR), P3', 3),
(29, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple M4 (9 nhân hoặc 10 nhân CPU)', 4),
(29, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'GPU 10 nhân hỗ trợ Ray Tracing | RAM 8GB / 16GB', 5),
(29, 'Camera & Âm thanh', 'Camera sau', '12MP Wide (f/1.8) + Cảm biến LiDAR, quay ProRes 4K', 6),
(29, 'Camera & Âm thanh', 'Camera trước', '12MP TrueDepth đặt cạnh ngang (Face ID + Center Stage)', 7),
(29, 'Camera & Âm thanh', 'Âm thanh', 'Hệ thống 4 loa Stereo, 4 micro chuẩn phòng thu', 8),
(29, 'Pin & Kết nối', 'Pin & Sạc', '31.29Wh (lên đến 10 giờ), cổng Thunderbolt / USB 4 (40Gbps)', 9),
(29, 'Pin & Kết nối', 'Phụ kiện & Kết nối', 'Hỗ trợ Apple Pencil Pro, Magic Keyboard | Wi-Fi 6E, BT 5.3', 10),
(29, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '249.7 x 177.5 x 5.3 mm | 444g', 11),
(29, 'Pin & Kết nối', 'Hệ điều hành', 'iPadOS 17 / 18', 12);

-- 30. iPad Gen 10 10.9 inch WiFi
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(30, 'Màn hình', 'Công nghệ màn hình', 'Liquid Retina IPS LCD, True Tone', 1),
(30, 'Màn hình', 'Kích thước màn hình', '10.9 inch (2360 x 1640 pixels, 264 ppi)', 2),
(30, 'Màn hình', 'Độ sáng', '500 nits', 3),
(30, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Apple A14 Bionic (6 nhân)', 4),
(30, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'GPU 4 nhân, Neural Engine 16 nhân | RAM 4GB', 5),
(30, 'Camera & Âm thanh', 'Camera sau', '12MP Wide (f/1.8), quay video 4K 60fps', 6),
(30, 'Camera & Âm thanh', 'Camera trước', '12MP Ultra Wide cạnh ngang (Center Stage)', 7),
(30, 'Camera & Âm thanh', 'Âm thanh & Bảo mật', 'Loa Stereo 2 chiều, Touch ID tích hợp nút nguồn', 8),
(30, 'Pin & Kết nối', 'Pin & Sạc', '28.6Wh (lên đến 10 giờ), cổng USB-C 2.0', 9),
(30, 'Pin & Kết nối', 'Phụ kiện & Kết nối', 'Hỗ trợ Apple Pencil (USB-C / Gen 1) | Wi-Fi 6, BT 5.2', 10),
(30, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '248.6 x 179.5 x 7 mm | 477g', 11),
(30, 'Pin & Kết nối', 'Hệ điều hành', 'iPadOS 17 / 18', 12);

-- 31. Samsung Galaxy Tab S10+ 5G
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(31, 'Màn hình', 'Công nghệ màn hình', 'Dynamic AMOLED 2X, 120Hz, chống chói Anti-Reflection', 1),
(31, 'Màn hình', 'Kích thước màn hình', '12.4 inch WQXGA+ (2800 x 1752 pixels)', 2),
(31, 'Màn hình', 'Độ sáng', '650 nits (HBM)', 3),
(31, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'MediaTek Dimensity 9300+ (4nm)', 4),
(31, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'Immortalis-G720 MC12 | RAM 12GB', 5),
(31, 'Camera & Âm thanh', 'Camera sau', '13MP + 8MP Ultra Wide', 6),
(31, 'Camera & Âm thanh', 'Camera trước', '12MP Ultra Wide', 7),
(31, 'Camera & Âm thanh', 'Âm thanh', '4 loa tinh chỉnh bởi AKG, hỗ trợ Dolby Atmos', 8),
(31, 'Pin & Kết nối', 'Pin & Sạc', '10090 mAh, sạc nhanh 45W', 9),
(31, 'Pin & Kết nối', 'Tính năng & Độ bền', 'Kèm bút S Pen, kháng nước bụi IP68, 5G, Wi-Fi 6E, thẻ microSD', 10),
(31, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '285.4 x 185.4 x 5.6 mm | 576g', 11),
(31, 'Pin & Kết nối', 'Hệ điều hành', 'Android 14 (One UI 6.1.1, Galaxy AI)', 12);

-- 32. Samsung Galaxy Tab A9+ WiFi
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(32, 'Màn hình', 'Công nghệ màn hình', 'TFT LCD, 90Hz', 1),
(32, 'Màn hình', 'Kích thước màn hình', '11 inch WUXGA (1920 x 1200 pixels)', 2),
(32, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 695 5G (6nm)', 3),
(32, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'Adreno 619 | RAM 4GB / 8GB', 4),
(32, 'Camera & Âm thanh', 'Camera sau', '8MP (Auto Focus)', 5),
(32, 'Camera & Âm thanh', 'Camera trước', '5MP', 6),
(32, 'Camera & Âm thanh', 'Âm thanh', '4 loa Quad Speakers hỗ trợ Dolby Atmos', 7),
(32, 'Pin & Kết nối', 'Pin & Sạc', '7040 mAh, sạc nhanh 15W (USB-C)', 8),
(32, 'Pin & Kết nối', 'Kết nối & Mở rộng', 'Wi-Fi 5, Bluetooth 5.1, Jack 3.5mm, khe thẻ nhớ microSD tối đa 1TB', 9),
(32, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '257.1 x 168.7 x 6.9 mm | 480g', 10),
(32, 'Pin & Kết nối', 'Hệ điều hành', 'Android 13 / 14 (One UI)', 11);

-- 33. Xiaomi Pad 7
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(33, 'Màn hình', 'Công nghệ màn hình', 'IPS LCD 3.2K, 144Hz, Dolby Vision, HDR10', 1),
(33, 'Màn hình', 'Kích thước màn hình', '11.2 inch (3200 x 2136 pixels, tỉ lệ 3:2)', 2),
(33, 'Màn hình', 'Độ sáng', '800 nits', 3),
(33, 'Vi xử lý & Đồ họa', 'Chipset (CPU)', 'Qualcomm Snapdragon 7+ Gen 3 (4nm)', 4),
(33, 'Vi xử lý & Đồ họa', 'GPU & RAM', 'Adreno 732 | RAM 8GB / 12GB LPDDR5X', 5),
(33, 'Camera & Âm thanh', 'Camera sau', '13MP (f/2.2), quay 4K 30fps', 6),
(33, 'Camera & Âm thanh', 'Camera trước', '8MP (f/2.28)', 7),
(33, 'Camera & Âm thanh', 'Âm thanh', '4 loa Stereo hỗ trợ Dolby Atmos & Hi-Res Audio', 8),
(33, 'Pin & Kết nối', 'Pin & Sạc', '8850 mAh, sạc nhanh Turbo 45W (USB-C 3.2 Gen 1)', 9),
(33, 'Pin & Kết nối', 'Kết nối & Chất liệu', 'Vỏ kim loại nguyên khối | Wi-Fi 6E, BT 5.4, hỗ trợ Focus Pen', 10),
(33, 'Pin & Kết nối', 'Kích thước & Trọng lượng', '251.2 x 173.4 x 6.18 mm | 500g', 11),
(33, 'Pin & Kết nối', 'Hệ điều hành', 'Xiaomi HyperOS 2 (Android 15)', 12);

-- ============================================================================
-- 4. MÀN HÌNH & PC (product_id: 34 -> 38)
-- ============================================================================

-- 34. Màn hình LG UltraGear 27GS75Q 27" 2K 180Hz
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(34, 'Hiển thị', 'Kích thước & Tỷ lệ', '27 inch (16:9)', 1),
(34, 'Hiển thị', 'Độ phân giải', 'QHD 2K (2560 x 1440 pixels)', 2),
(34, 'Hiển thị', 'Tấm nền', 'IPS chống chói (Anti-Glare)', 3),
(34, 'Hiển thị', 'Tần số quét', '180Hz (Overclock lên 200Hz)', 4),
(34, 'Hiển thị', 'Thời gian phản hồi', '1ms (GtG at Faster)', 5),
(34, 'Hiển thị', 'Độ sáng & Độ phủ màu', '300 nits | 99% sRGB, HDR10', 6),
(34, 'Công nghệ & Cổng kết nối', 'Công nghệ đồng bộ', 'NVIDIA G-Sync Compatible, AMD FreeSync', 7),
(34, 'Công nghệ & Cổng kết nối', 'Cổng xuất hình', '2x HDMI 2.0, 1x DisplayPort 1.4, Jack tai nghe 3.5mm', 8),
(34, 'Công nghệ & Cổng kết nối', 'Công thái học & VESA', 'Nâng hạ độ cao, xoay dọc Pivot 90°, ngàm VESA 100x100mm', 9);

-- 35. Màn hình Samsung Odyssey G5 27" 2K 165Hz
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(35, 'Hiển thị', 'Kích thước & Tỷ lệ', '27 inch (16:9)', 1),
(35, 'Hiển thị', 'Độ phân giải', 'QHD 2K (2560 x 1440 pixels)', 2),
(35, 'Hiển thị', 'Tấm nền', 'Fast IPS / VA (tùy phiên bản G50D / G55C)', 3),
(35, 'Hiển thị', 'Tần số quét', '165Hz / 180Hz', 4),
(35, 'Hiển thị', 'Thời gian phản hồi', '1ms (MPRT / GtG)', 5),
(35, 'Hiển thị', 'Độ sáng & Độ phủ màu', '300–350 nits, VESA DisplayHDR 400, 99% sRGB', 6),
(35, 'Công nghệ & Cổng kết nối', 'Công nghệ đồng bộ', 'AMD FreeSync, hỗ trợ G-Sync Compatible, Black Equalizer', 7),
(35, 'Công nghệ & Cổng kết nối', 'Cổng xuất hình', '1x DisplayPort 1.2, 1x HDMI 2.0, Jack tai nghe 3.5mm', 8),
(35, 'Công nghệ & Cổng kết nối', 'Công thái học & VESA', 'Nghiêng/Nâng hạ/Xoay, hỗ trợ ngàm VESA 100x100mm', 9);

-- 36. Màn hình Dell UltraSharp U2724D 27" 2K 120Hz
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(36, 'Hiển thị', 'Kích thước & Tỷ lệ', '27 inch (16:9)', 1),
(36, 'Hiển thị', 'Độ phân giải', 'QHD 2K (2560 x 1440 pixels)', 2),
(36, 'Hiển thị', 'Tấm nền', 'IPS Black (tương phản 2000:1, màu đen sâu vượt trội)', 3),
(36, 'Hiển thị', 'Tần số quét', '120Hz', 4),
(36, 'Hiển thị', 'Thời gian phản hồi', '5ms (GtG Fast)', 5),
(36, 'Hiển thị', 'Độ sáng & Độ phủ màu', '350 nits | 100% sRGB, 100% BT.709, 98% DCI-P3 (Delta E < 2)', 6),
(36, 'Công nghệ & Cổng kết nối', 'Bảo vệ mắt', 'ComfortView Plus giảm ánh sáng xanh (chứng nhận TÜV 5 sao)', 7),
(36, 'Công nghệ & Cổng kết nối', 'Cổng kết nối', '1x HDMI 2.1, 2x DisplayPort 1.4 (In/Out MST), 1x USB-C Hub, 4x USB-A, Audio Out', 8),
(36, 'Công nghệ & Cổng kết nối', 'Công thái học & VESA', 'Nâng hạ, xoay ngang/dọc Pivot, ngàm VESA 100x100mm', 9);

-- 37. Màn hình ASUS ProArt PA278QV 27" 2K
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(37, 'Hiển thị', 'Kích thước & Tỷ lệ', '27 inch (16:9)', 1),
(37, 'Hiển thị', 'Độ phân giải', 'WQHD 2K (2560 x 1440 pixels)', 2),
(37, 'Hiển thị', 'Tấm nền', 'IPS góc nhìn rộng 178°, chống chói', 3),
(37, 'Hiển thị', 'Tần số quét', '75Hz (Adaptive-Sync 48–75Hz)', 4),
(37, 'Hiển thị', 'Thời gian phản hồi', '5ms (GtG)', 5),
(37, 'Hiển thị', 'Độ sáng & Độ phủ màu', '350 nits | 100% sRGB, 100% Rec.709, Calman Verified (Delta E < 2)', 6),
(37, 'Công nghệ & Cổng kết nối', 'Tính năng đồ họa', 'ProArt Preset, ProArt Palette, QuickFit Virtual Scale', 7),
(37, 'Công nghệ & Cổng kết nối', 'Cổng xuất hình', 'DisplayPort 1.2, Mini DisplayPort, HDMI 1.4, Dual-link DVI-D, 4x USB 3.0 Hub, Loa 2Wx2', 8),
(37, 'Công nghệ & Cổng kết nối', 'Công thái học & VESA', 'Nâng hạ 150mm, xoay dọc ±90°, ngàm VESA 100x100mm', 9);

-- 38. Apple Mac Mini M4
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(38, 'Vi xử lý & Đồ họa', 'CPU', 'Apple M4 10 nhân (4 nhân hiệu năng + 6 nhân tiết kiệm điện)', 1),
(38, 'Vi xử lý & Đồ họa', 'GPU', 'Apple GPU 10 nhân hỗ trợ Ray Tracing phần cứng', 2),
(38, 'Vi xử lý & Đồ họa', 'Neural Engine', '16 nhân xử lý AI tốc độ cao', 3),
(38, 'Bộ nhớ & Lưu trữ', 'RAM', '16GB Unified Memory (băng thông 120GB/s)', 4),
(38, 'Bộ nhớ & Lưu trữ', 'Ổ cứng SSD', '256GB / 512GB NVMe SSD', 5),
(38, 'Pin & Cổng kết nối', 'Cổng mặt trước', '2x USB-C (USB 3, 10Gbps), 1x Jack tai nghe 3.5mm trở kháng cao', 6),
(38, 'Pin & Cổng kết nối', 'Cổng mặt sau', '3x Thunderbolt 4, 1x HDMI 2.1, 1x Gigabit Ethernet (tùy chọn 10Gb)', 7),
(38, 'Pin & Cổng kết nối', 'Xuất màn hình & Không dây', 'Hỗ trợ tối đa 3 màn hình (lên đến 6K) | Wi-Fi 6E, Bluetooth 5.3', 8),
(38, 'Thiết kế & Trọng lượng', 'Kích thước & Trọng lượng', '12.7 x 12.7 x 5.0 cm | 0.67 kg (Nhôm tái chế)', 9),
(38, 'Thiết kế & Trọng lượng', 'Hệ điều hành', 'macOS Sequoia (Apple Intelligence)', 10);

-- ============================================================================
-- 5. ÂM THANH: TAI NGHE & LOA (product_id: 39 -> 43)
-- ============================================================================

-- 39. Tai nghe Apple AirPods Pro 2 USB-C
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(39, 'Âm thanh & Chống ồn', 'Chip xử lý âm thanh', 'Apple H2 (tai nghe) + Apple U1 (hộp sạc Find My)', 1),
(39, 'Âm thanh & Chống ồn', 'Chống ồn chủ động', 'ANC thế hệ 2 (gấp đôi hiệu quả), Xuyên âm thích ứng, Nhận biết hội thoại', 2),
(39, 'Âm thanh & Chống ồn', 'Công nghệ âm thanh', 'Adaptive EQ, Personalized Spatial Audio (Âm thanh không gian)', 3),
(39, 'Pin & Kết nối', 'Thời lượng pin', '6 giờ nghe liên tục (tắt/bật ANC), tổng 30 giờ với hộp sạc MagSafe', 4),
(39, 'Pin & Kết nối', 'Sạc & Kháng nước', 'USB-C, MagSafe, sạc Apple Watch, Qi | Chuẩn IP54 (tai nghe & hộp)', 5),
(39, 'Pin & Kết nối', 'Kết nối & Trọng lượng', 'Bluetooth 5.3 | Tai nghe 5.3g/bên, hộp sạc 50.8g', 6);

-- 40. Tai nghe Samsung Galaxy Buds3 Pro
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(40, 'Âm thanh & Chống ồn', 'Driver âm thanh', 'Loa 2 chiều (Woofer 10.5mm + Tweeter phẳng 6.1mm), Amply kép', 1),
(40, 'Âm thanh & Chống ồn', 'Chống ồn chủ động', 'ANC thông minh Galaxy AI, tự động nhận diện còi báo & giọng nói', 2),
(40, 'Âm thanh & Chống ồn', 'Chất lượng âm thanh', '24-bit/96kHz Samsung Seamless Codec (SSC UHQ), 360 Audio', 3),
(40, 'Pin & Kết nối', 'Thời lượng pin', '6 giờ (bật ANC) / 7 giờ (tắt ANC), tổng 26–30 giờ kèm hộp sạc', 4),
(40, 'Pin & Kết nối', 'Kháng nước & Thiết kế', 'Chuẩn IP57, dải đèn Blade Lights trên thân tai nghe', 5),
(40, 'Pin & Kết nối', 'Kết nối & Trọng lượng', 'Bluetooth 5.4, USB-C & sạc không dây | Tai nghe 5.4g/bên', 6);

-- 41. Tai nghe chụp tai Sony WH-1000XM5
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(41, 'Âm thanh & Chống ồn', 'Driver & Bộ xử lý', 'Driver 30mm sợi carbon | Bộ xử lý HD QN1 + V1 tích hợp', 1),
(41, 'Âm thanh & Chống ồn', 'Chống ồn chủ động', '8 micro chống ồn ANC hàng đầu, Auto NC Optimizer', 2),
(41, 'Âm thanh & Chống ồn', 'Codec & Công nghệ', 'LDAC, AAC, SBC, DSEE Extreme, Hi-Res Audio Wireless, Speak-to-Chat', 3),
(41, 'Pin & Kết nối', 'Thời lượng pin', '30 giờ (bật ANC) / 40 giờ (tắt ANC), sạc nhanh 3 phút nghe 3 giờ', 4),
(41, 'Pin & Kết nối', 'Kết nối', 'Bluetooth 5.2 (Multipoint 2 thiết bị cùng lúc), Jack 3.5mm, USB-C', 5),
(41, 'Pin & Kết nối', 'Trọng lượng', '250g (kèm hộp đựng du lịch)', 6);

-- 42. Loa Bluetooth JBL Charge 5
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(42, 'Âm thanh & Chống ồn', 'Công suất', '40W RMS (Woofer 30W + Tweeter 10W)', 1),
(42, 'Âm thanh & Chống ồn', 'Hệ thống loa & Tần số', 'Driver Racetrack 52x90mm + Tweeter 20mm + 2 màng thụ động | 60Hz–20kHz', 2),
(42, 'Âm thanh & Chống ồn', 'Kết nối nhiều loa', 'JBL PartyBoost ghép nối hàng trăm loa tương thích', 3),
(42, 'Pin & Kết nối', 'Thời lượng pin', '7500 mAh (nghe nhạc liên tục lên đến 20 giờ), sạc đầy 4 giờ', 4),
(42, 'Pin & Kết nối', 'Sạc ngược & Kháng nước', 'Sạc USB-C vào, cổng USB-A sạc ngược như pin dự phòng | Chuẩn IP67', 5),
(42, 'Pin & Kết nối', 'Kết nối & Trọng lượng', 'Bluetooth 5.1 | 223 x 96.5 x 94 mm | 0.96 kg', 6);

-- 43. Loa Bluetooth Marshall Emberton III
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(43, 'Âm thanh & Chống ồn', 'Công suất & Amply', '2x 38W Class D (âm thanh đa hướng 360° True Stereophonic)', 1),
(43, 'Âm thanh & Chống ồn', 'Hệ thống loa & Tần số', '2x Driver toàn dải 2" 10W + 2 màng cộng hưởng | 65Hz–20kHz', 2),
(43, 'Âm thanh & Chống ồn', 'Micro & Tính năng mới', 'Tích hợp Micro đàm thoại rảnh tay, Dynamic Loudness tự cân bằng âm', 3),
(43, 'Pin & Kết nối', 'Thời lượng pin', 'Hơn 32 giờ chơi nhạc, sạc nhanh 20 phút dùng 6 giờ (USB-C)', 4),
(43, 'Pin & Kết nối', 'Kháng nước / bụi', 'Chuẩn IP67 (chống bụi & ngâm nước sâu 1m trong 30 phút)', 5),
(43, 'Pin & Kết nối', 'Kết nối & Trọng lượng', 'Bluetooth 5.3 LE Audio | 160 x 68 x 76.9 mm | 0.67 kg', 6);

-- ============================================================================
-- 6. ĐỒNG HỒ THÔNG MINH (product_id: 44 -> 46)
-- ============================================================================

-- 44. Apple Watch Series 10 GPS 42mm
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(44, 'Màn hình & Thiết kế', 'Kích thước mặt', '42mm (vỏ Nhôm tái chế mỏng chỉ 9.7mm)', 1),
(44, 'Màn hình & Thiết kế', 'Công nghệ màn hình', 'Wide-angle OLED LTPO3 Always-On, sáng 2000 nits', 2),
(44, 'Màn hình & Thiết kế', 'Mặt kính & Kháng nước', 'Kính Ion-X cường lực | Chống nước 50m (WR50) + IP6X', 3),
(44, 'Tính năng & Pin', 'Chip xử lý', 'Apple S10 SiP lõi kép 64-bit, Neural Engine 4 nhân', 4),
(44, 'Tính năng & Pin', 'Sức khỏe & Thể thao', 'ECG, SpO2, Nhịp tim, Nhiệt độ cổ tay, Cảm biến độ sâu & nhiệt độ nước', 5),
(44, 'Tính năng & Pin', 'Pin & Kết nối', '18 giờ (36 giờ Chế độ nguồn điện thấp), sạc nhanh 0–80% trong 30 phút | watchOS 11', 6);

-- 45. Samsung Galaxy Watch7 44mm Bluetooth
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(45, 'Màn hình & Thiết kế', 'Kích thước mặt', '44mm (44.4 x 44.4 x 9.7 mm, nặng 33.8g)', 1),
(45, 'Màn hình & Thiết kế', 'Công nghệ màn hình', '1.5 inch Super AMOLED (480 x 480 pixels), Always-On', 2),
(45, 'Màn hình & Thiết kế', 'Chất liệu & Kháng nước', 'Viền Armor Aluminum, kính Sapphire | 5ATM + IP68 + MIL-STD-810H', 3),
(45, 'Tính năng & Pin', 'Chip & Bộ nhớ', 'Exynos W1000 (3nm, 5 nhân) | RAM 2GB + ROM 32GB', 4),
(45, 'Tính năng & Pin', 'Sức khỏe & Định vị', 'Cảm biến BioActive thế hệ mới, AGEs, ECG, BIA, GPS băng tần kép (L1+L5)', 5),
(45, 'Tính năng & Pin', 'Pin & Kết nối', '425 mAh (lên đến 40 giờ) | Wear OS 5 (One UI 6 Watch), BT 5.3, Wi-Fi, NFC', 6);

-- 46. Đồng hồ thông minh Garmin Forerunner 265
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(46, 'Màn hình & Thiết kế', 'Kích thước mặt', '46mm (46.1 x 46.1 x 12.9 mm, nặng 47g)', 1),
(46, 'Màn hình & Thiết kế', 'Công nghệ màn hình', '1.3 inch AMOLED cảm ứng (416 x 416 pixels)', 2),
(46, 'Màn hình & Thiết kế', 'Chất liệu & Kháng nước', 'Kính Corning Gorilla Glass 3, viền Polyme gia cố sợi | Chống nước 5ATM', 3),
(46, 'Tính năng & Pin', 'Định vị GPS', 'Đa băng tần (Multi-band GNSS + công nghệ SatIQ chính xác cao)', 4),
(46, 'Tính năng & Pin', 'Thể thao & Sức khỏe', 'Training Readiness, HRV Status, Garmin Elevate nhịp tim, Pulse Ox, bộ nhớ nhạc 8GB', 5),
(46, 'Tính năng & Pin', 'Pin & Kết nối', 'Chế độ đồng hồ thông minh lên đến 13 ngày | Chế độ GPS 20 giờ | Tương thích iOS & Android', 6);

-- ============================================================================
-- 7. PHỤ KIỆN: SẠC & GAMING GEAR (product_id: 47 -> 50)
-- ============================================================================

-- 47. Củ sạc nhanh Anker Nano II 65W GaN II
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(47, 'Thông số kỹ thuật', 'Công suất tối đa', '65W (sạc tốt cho MacBook Air/Pro, iPad, iPhone, Samsung)', 1),
(47, 'Thông số kỹ thuật', 'Cổng kết nối', '1x USB-C (hoặc 2C + 1A tùy bản 3 cổng)', 2),
(47, 'Thông số kỹ thuật', 'Công nghệ sạc nhanh', 'GaN II (Gallium Nitride thế hệ 2), PowerIQ 3.0, PD 3.0, PPS', 3),
(47, 'Thông số kỹ thuật', 'Đầu ra (Output)', '5V=3A / 9V=3A / 15V=3A / 20V=3.25A (65W Max)', 4),
(47, 'Thông số kỹ thuật', 'An toàn & Thiết kế', 'ActiveShield kiểm soát nhiệt độ thông minh, chân cắm gập gọn | 112g', 5);

-- 48. Sạc dự phòng Anker Zolo 20000mAh 30W
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(48, 'Thông số kỹ thuật', 'Dung lượng pin', '20000 mAh (lõi pin mật độ cao)', 1),
(48, 'Thông số kỹ thuật', 'Công suất sạc nhanh', '30W Max (PD 3.0 / PowerIQ 3.0), hỗ trợ sạc nhanh iPhone/Samsung/iPad', 2),
(48, 'Thông số kỹ thuật', 'Cổng & Cáp tích hợp', 'Tích hợp sẵn cáp USB-C bện dù bền bỉ + 1 cổng USB-C + 1 cổng USB-A', 3),
(48, 'Thông số kỹ thuật', 'Màn hình & An toàn', 'Màn hình LED hiển thị % pin chính xác, công nghệ bảo vệ nhiệt ActiveShield 2.0', 4),
(48, 'Thông số kỹ thuật', 'Kích thước & Trọng lượng', '119.9 x 73.4 x 31.4 mm | 353g (được phép mang lên máy bay)', 5);

-- 49. Chuột không dây Logitech MX Master 3S
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(49, 'Thông số kỹ thuật', 'Cảm biến & DPI', 'Darkfield độ chính xác cao (chạy trên mặt kính), 200 – 8000 DPI', 1),
(49, 'Thông số kỹ thuật', 'Switch & Con lăn', 'Quiet Clicks (giảm 90% tiếng ồn) + Con lăn điện từ MagSpeed (1000 dòng/giây)', 2),
(49, 'Thông số kỹ thuật', 'Kết nối', 'Bluetooth Low Energy + Đầu thu Logi Bolt USB (chuyển nhanh 3 thiết bị Easy-Switch)', 3),
(49, 'Thông số kỹ thuật', 'Pin & Sạc', 'Pin Li-Po 500 mAh dùng lên đến 70 ngày, sạc nhanh USB-C (1 phút dùng 3 giờ)', 4),
(49, 'Thông số kỹ thuật', 'Tương thích & Trọng lượng', 'Windows, macOS, Linux, iPadOS | 124.9 x 84.3 x 51 mm | 141g', 5);

-- 50. Bàn phím cơ Logitech G Pro X TKL Lightspeed
INSERT INTO product_specs (product_id, group_name, spec_name, spec_value, sort_order) VALUES
(50, 'Thông số kỹ thuật', 'Kiểu dáng & Layout', 'Tenkeyless (TKL - 87 phím không numpad), chuẩn Esports', 1),
(50, 'Thông số kỹ thuật', 'Switch & Keycap', 'GX Tactile / Linear / Clicky | Keycap PBT Double-shot chống bóng', 2),
(50, 'Thông số kỹ thuật', 'Kết nối 3 chế độ', 'LIGHTSPEED Wireless 2.4GHz (1ms), Bluetooth, Dây USB-C có thể tháo rời', 3),
(50, 'Thông số kỹ thuật', 'Đèn nền & Tính năng', 'LIGHTSYNC RGB từng phím, nút Game Mode, con lăn âm lượng kim loại', 4),
(50, 'Thông số kỹ thuật', 'Pin & Kích thước', 'Pin lên đến 50 giờ | 352 x 150 x 34 mm (kèm hộp cứng bảo vệ)', 5);

COMMIT;
