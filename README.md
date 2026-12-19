# ZaloMover

Chuyển dữ liệu Zalo từ ổ C sang ổ khác (D, E...) để giảm tải ổ hệ thống, dành cho người không rành kỹ thuật: chỉ cần bấm chuột.

Tool tự tìm các thư mục Zalo đang có, sao chép sang ổ đích, đối chiếu số lượng file, đổi tên bản gốc thành `-Old` để dự phòng rồi tạo liên kết (junction) tại chỗ cũ. Khi Zalo đã mở được từ vị trí mới, nút **Xoá bản cũ (-Old)** mới bật lên để giải phóng ổ C.

## Cách dùng

1. Chạy `Chay-Tool.bat` (hoặc `ZaloMover.ps1`).
2. Chọn ổ đích trong danh sách (chỉ hiện ổ còn trống ≥ 1 GB).
3. Bấm **Chuyển sang ổ mới**. Tool tự tắt Zalo nếu đang chạy, sao chép dữ liệu, kiểm tra rồi tạo liên kết.
4. Mở Zalo, đăng nhập, kiểm tra tin nhắn / file / media. Khi cửa sổ Zalo hiện bình thường, nút **Xoá bản cũ (-Old)** sẽ sáng lên.
5. Bấm **Xoá bản cũ (-Old)** → xác nhận. Xong.

Nếu Zalo không mở được sau khi chuyển: bấm **Khôi phục về chỗ cũ** — tool gỡ liên kết, trả dữ liệu về nguyên chỗ trên ổ C, rồi xoá bản sao trên ổ kia.

## Tool làm gì

| Thư mục | Vị trí gốc |
|---|---|
| ZaloData | `%APPDATA%\ZaloData` |
| Zalo (chương trình) | `%LOCALAPPDATA%\Programs\Zalo` |
| zalo-updater | `%LOCALAPPDATA%\zalo-updater` |
| ZaloPC | `%LOCALAPPDATA%\ZaloPC` (chỉ có ở bản Zalo cũ) |
| Zalo Received Files | `%USERPROFILE%\Documents\Zalo Received Files` (chỉ có ở bản cũ) |

Tool chỉ đụng những thư mục thực sự tồn tại trên máy. Bản Zalo 26.x chỉ còn `ZaloData`, chương trình Zalo và `zalo-updater`.

Với mỗi thư mục:

1. Sao chép sang `<ổ đích>:\Zalo\<tên thư mục>` bằng `robocopy` (giữ nguyên thuộc tính file).
2. Đếm số file nguồn và đích — thiếu thì dừng, không đổi gì.
3. Đổi tên thư mục gốc thành `<tên>-Old`.
4. Tạo junction bằng `mklink /J` trỏ từ chỗ cũ sang ổ mới. Nếu tạo liên kết lỗi thì tự đổi tên `-Old` về lại.

Không cần quyền admin, không cần cài đặt gì thêm — chỉ cần Windows 10/11 với PowerShell có sẵn.

## Ghi chú

- Đừng xoá thư mục `<ổ đích>:\Zalo` sau khi chuyển — đó là dữ liệu Zalo đang sống.
- Khi cài lại Windows: cài Zalo mới, rồi chạy tool và chọn ổ đang chứa `Zalo\` để tạo lại liên kết (tool hiện chỉ hỗ trợ tạo lại bằng tay qua `mklink /J "<chỗ cũ>" "<ổ>\Zalo\<tên>"`).
- Zalo bản 26.x tự cập nhật bình thường khi chương trình và `zalo-updater` đã được liên kết.
- Nếu Zalo bị lỗi sau khi chuyển, dùng **Khôi phục về chỗ cũ**.

## Tự kiểm tra

```
powershell -NoProfile -ExecutionPolicy Bypass -File ZaloMover.ps1 -SelfTest
```

Chạy thử toàn bộ chuỗi sao chép → xoá bản cũ → khôi phục trên thư mục giả trong `%TEMP%`, in PASS/FAIL, không đụng Zalo thật.

## Giấy phép

MIT
