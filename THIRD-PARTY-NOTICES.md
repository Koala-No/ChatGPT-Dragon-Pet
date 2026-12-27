# 素材与第三方组件

## 角色和设计

白龙娘的形象参考 [Pixiv 作品 148186519 的第 4 张图](https://www.pixiv.net/artworks/148186519)，桌面互动的设计参考 [bailong-desktop-pet](https://github.com/jingh12312-rgb/bailong-desktop-pet)。本项目使用 imagegen 绘制 Q 版角色和动作差分，程序在运行时合成攀爬、绳索和花草。

项目代码和文档采用 MIT-FC 1.0。原作、标识和第三方素材的权利归各自权利人，复用相关内容时请遵循相应授权。

宣传片的云海背景由 imagegen 绘制，原创配乐由 Sound 生成。实机演示使用独立 Windows 桌面，画面中的 Windows 壁纸和系统界面来自 Microsoft。

## 发行包中的组件

| 组件 | 用途 | 许可 |
| --- | --- | --- |
| [libwebp](https://chromium.googlesource.com/webm/libwebp/) | 贴图编码、解码与缩放 | [BSD 许可](licenses/libwebp-LICENSE.txt) |
| [libwebp-sys 0.14.5](https://crates.io/crates/libwebp-sys/0.14.5) | Rust 与 libwebp 的接口 | [MIT 许可](licenses/libwebp-sys-LICENSE.txt) |

源码中的许可全文位于 `licenses/`。Windows 发行包将它们和 `LICENSE` 一起放在应用目录。制作贴图时使用的 Rust 构建依赖由 `native/bailong_pixels/Cargo.lock` 锁定。
