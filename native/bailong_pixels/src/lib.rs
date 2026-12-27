use libwebp_sys::*;

/// Decode a resource directly into Win32 premultiplied pixels. The decoder owns
/// its scratch storage. The caller owns the mapped resource and destination.
///
/// # Safety
/// The source is readable for len bytes. The destination is writable for
/// stride * height bytes and must be disjoint from the source.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn sprite_decode(
    src: *const u8,
    len: usize,
    dst: *mut u8,
    stride: i32,
    width: i32,
    height: i32,
) -> i32 {
    let Ok(mut config) = WebPDecoderConfig::new() else {
        return -1;
    };
    let status = unsafe { WebPGetFeatures(src, len, &mut config.input) };
    if status != VP8StatusCode::VP8_STATUS_OK {
        return status as i32;
    }
    if width < 1 || height < 1 || width > stride / 4 {
        return -2;
    }
    config.output.colorspace = WEBP_CSP_MODE::MODE_bgrA;
    config.output.is_external_memory = 1;
    config.output.u.RGBA = WebPRGBABuffer {
        rgba: dst,
        stride,
        size: stride as usize * height as usize,
    };
    config.options.use_threads = 1;
    if config.input.width != width || config.input.height != height {
        config.options.use_scaling = 1;
        config.options.scaled_width = width;
        config.options.scaled_height = height;
    }
    let status = unsafe { WebPDecode(src, len, &mut config) };
    unsafe { WebPFreeDecBuffer(&mut config.output) };
    status as i32
}
