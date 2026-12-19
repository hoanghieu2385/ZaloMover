# ZaloMover

Chuyển dữ liệu Zalo từ ổ C sang ổ khác (D, E...) để giảm tải ổ hệ thống, dành cho người không rành kỹ thuật: chỉ cần bấm chuột.

Tool tự tìm các thư mục Zalo đang có, sao chép sang ổ đích, đối chiếu số lượng file, đổi tên bản gốc thành `-Old` để dự phòng rồi tạo liên kết (junction) tại chỗ cũ. Sau khi chuyển xong tool báo **Đã chuyển xong**; khi bạn mở được Zalo từ vị trí mới, tool hỏi có **xoá bản cũ (-Old)** để giải phóng ổ C không.

## Tính năng

- Chọn thư mục muốn chuyển (chỉ hiện thư mục thực sự có trên máy): `ZaloData`, `Zalo`, `zalo-updater`, `ZaloPC`, `Zalo Received Files`.
- Chọn ổ đích (chỉ hiện ổ còn trống ≥ 1 GB), kiểm tra đủ chỗ trước khi copy.
- **Tạo lối tắt** Desktop / Start Menu (Programs) — lối tắt luôn trỏ về đường dẫn gốc trên ổ C (`%LOCALAPPDATA%\Programs\Zalo\Zalo.exe`), chạy qua liên kết, nên khôi phục hay đổi chỗ không bị hỏng.
- **Tự sửa lối tắt hỏng**: mỗi lần mở tool và sau khi khôi phục, lối tắt Zalo nào trỏ sai chỗ (ví dụ còn trỏ `D:\Zalo\...`) sẽ được trỏ lại về ổ C.
- Tự tắt Zalo trước khi làm, copy → đếm file nguồn/đích → đổi tên `-Old` → `mklink /J`. Lỗi ở bước nào thì tự trả lại bước đó.
- **Xoá bản cũ (-Old)**: chỉ bật sau khi thấy cửa sổ Zalo mở được từ vị trí mới; tool cũng tự hỏi ngay lúc đó.
- **Khôi phục về chỗ cũ**: gỡ liên kết, trả dữ liệu về ổ C (từ `-Old` nếu còn, không thì chép ngược từ ổ mới), xoá bản sao bên ổ mới, sửa lối tắt về ổ C.

## Cách dùng

1. Chạy `ZaloMover.exe` (không cần cài đặt, không cần quyền admin — chỉ cần Windows 10/11).
2. Tích thư mục muốn chuyển, chọn ổ đích.
3. Bấm **Chuyển sang ổ mới**. Tool tự tắt Zalo nếu đang chạy, sao chép dữ liệu, kiểm tra rồi tạo liên kết → hiện thông báo **Đã chuyển xong**.
4. Mở Zalo, đăng nhập, kiểm tra tin nhắn / file / media. Khi cửa sổ Zalo hiện bình thường, tool hỏi *"Xoá các thư mục Zalo cũ (-Old) trên ổ C?"* → chọn **Yes** để xoá, **No** để giữ lại.
5. Nếu bỏ qua lúc đó, nút **Xoá bản cũ (-Old)** vẫn sáng để bấm sau.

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

## Build từ source

Source: `src/ZaloMover.cs` (C#, .NET Framework 4.x). Cần `csc.exe` có sẵn trong Windows 10/11 (không cần Visual Studio).

```
build.bat
```

Tạo `ZaloMover.exe` (~25 KB).

## Tự kiểm tra

```
ZaloMover.exe --selftest
```

Chạy thử toàn bộ chuỗi sao chép → xoá bản cũ → khôi phục → ghi/đọc lối tắt trên thư mục giả trong `%TEMP%`, in PASS/FAIL.

## Ghi chú

- Đừng xoá thư mục `<ổ đích>:\Zalo` sau khi chuyển — đó là dữ liệu Zalo đang sống.
- Khi cài lại Windows: cài Zalo mới, rồi tạo lại liên kết bằng tay: `mklink /J "<chỗ cũ>" "<ổ>\Zalo\<tên>"`.
- Zalo bản 26.x tự cập nhật bình thường khi chương trình và `zalo-updater` đã được liên kết.
- Nếu Zalo bị lỗi sau khi chuyển, dùng **Khôi phục về chỗ cũ**.

## Giấy phép

MIT
