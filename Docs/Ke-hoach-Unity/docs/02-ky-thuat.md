# Unity và cấu trúc kỹ thuật

## Bộ công cụ đề xuất

| Thành phần | Lựa chọn cho bản chuyển |
| --- | --- |
| Editor | Unity 6.6, bản 6000.6.11f1 theo ảnh tải của người dùng. Kiểm tra phiên bản thực tế sau khi cài xong. |
| Render | Universal 3D với URP. |
| Mã gameplay | C#, tách hành vi theo component. |
| Input | Unity Input System, hai action map Gameplay và UI. |
| Người chơi | CharacterController với chuyển động và trọng lực có chủ đích. |
| UI | uGUI và TextMeshPro, font hỗ trợ đủ tiếng Việt. |
| Kết nối | Netcode for GameObjects và Unity Transport theo mô hình host. |
| Asset GLB | Thử Unity glTFast cho bộ export đang có. |
| Dữ liệu cân bằng | ScriptableObject cho loại vật phẩm, thông số zombie, năng lực và nhiệm vụ. Trạng thái phiên nằm trong dữ liệu runtime. |

Đây là lựa chọn để thử với project. Khi Editor mở được, chọn phiên bản package tương thích trong Package Manager và lưu `manifest.json` cùng `packages-lock.json`.

Template URP tạo sẵn các asset cấu hình render. Input System có action map phục vụ gameplay và UI. [Tạo project URP](https://docs.unity.com/en-us/engine/6000.6/manual/render-pipelines/universal-render-pipeline/introduction/installing-and-configuring-urp/creating-a-urp-project/creating-a-new-project-with-urp), [cấu hình input UI](https://github.com/Unity-Technologies/InputSystem/blob/develop/Packages/com.unity.inputsystem/Documentation~/configure-ui-input-action-map.md)

## Tổ chức dự kiến

```text
Assets/_VungCachLy/
  Art/Models, Materials, Textures, Animations
  Audio
  Data/Items, Characters, Enemies, Story
  Prefabs/Players, Interactables, Enemies, UI
  Scenes/Bootstrap, Sandbox, CH01_HienNam
  Scripts/Player, Interaction, Session, Story, Combat, Inventory, UI
  Settings
SourceArt/
Docs/
```

`Bootstrap` sở hữu phiên và chuyển cảnh. `Sandbox` có một phòng, cửa và đoạn cầu thang để thử lỗi. `CH01_HienNam` chứa môi trường nhập từ Blender và các prefab tương tác.

Mỗi component chỉ nhận phần việc cần thiết. Ví dụ input gửi ý định dùng cửa, hệ thống phiên xác nhận thao tác, Door trình bày góc mở, UI đọc lời nhắc theo mục tiêu đang nhìn.

## Ánh xạ từ bản hiện tại

| Godot | Công việc Unity |
| --- | --- |
| PackedScene và Node3D | Prefab, Scene và GameObject/Transform |
| GDScript | Viết component C# từ hành vi và ca thử đã có |
| CharacterBody3D | Dựng movement và va chạm trên CharacterController |
| AnimationPlayer | Kiểm clip, tạo Animator và các chuyển trạng thái |
| Shader và WorldEnvironment | Dựng lại vật liệu URP, Lighting và Volume |
| RPC ENet | Viết yêu cầu và trạng thái đồng bộ bằng NGO |
| Control/CanvasLayer | Dựng Canvas, layout, focus và text bằng uGUI |
| Resource chứa thông số | ScriptableObject chứa cấu hình thiết kế |

## Module trong ảnh cài đặt

Editor, Visual Studio và Windows Build Support (IL2CPP) phù hợp bản PC Windows. Visual Studio cần có thành phần C++ và Windows SDK tương thích cho lúc build IL2CPP. UWP, Web và Dedicated Server phục vụ các đích xuất riêng. [Yêu cầu Windows](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/windows/requirements-and-compatibility)

## Công cụ quan sát

Khi triển khai, xác minh kết nối Blender MCP và project Unity đang mở. Với Unity MCP, kiểm tra khả năng đọc hierarchy, Console, Play Mode và chụp Game View trước khi giao sửa cảnh. Nếu connector chưa có, dùng Editor scripts và log để hoàn thành công việc có thể kiểm chứng, rồi thiết lập điều khiển editor theo công cụ tương thích.

Mỗi lần dựng model cần cho người dùng xem trong Blender. Mỗi lần tích hợp cần có ảnh hoặc clip Game View cùng kết quả build.

