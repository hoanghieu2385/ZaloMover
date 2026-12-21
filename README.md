# ZaloMover

Chuyển dữ liệu Zalo từ ổ C sang ổ khác (D, E...) để giảm tải ổ hệ thống. Không cần cài đặt, không cần quyền admin — chỉ cần Windows 10/11.

## Cách dùng

1. Chạy `ZaloMover.exe`.
2. Tích thư mục muốn chuyển, chọn ổ đích.
3. Bấm **Chuyển sang ổ mới**, chờ thanh tiến độ chạy xong.
4. Mở Zalo kiểm tra tin nhắn / file. Khi cửa sổ Zalo hiện lên, bấm **Yes** để xoá bản cũ (-Old) trên ổ C.

Nếu Zalo không mở được: bấm **Khôi phục về chỗ cũ**.

Chi tiết cách hoạt động, lối tắt, build: xem [`HUONG-DAN.txt`](HUONG-DAN.txt) (hoặc bấm **Hướng dẫn chi tiết** trong app).

## Cấu trúc

- `ZaloMover.exe` — chạy cái này.
- `HUONG-DAN.txt` — hướng dẫn chi tiết.
- `src/` — source (`ZaloMover.cs`) và `build.bat`.

## Build

```
src\build.bat
```

Cần `csc.exe` có sẵn trong Windows 10/11. Tự kiểm tra: `ZaloMover.exe --selftest`.

## Giấy phép

MIT
