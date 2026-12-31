use libwebp_sys::{WebPEncodeRGBA, WebPFree};
use std::{
    env, fs,
    io::{BufReader, Seek, SeekFrom, Write},
    path::Path,
    ptr, slice,
};

fn pack(input: &Path, output: &Path) -> Result<(), Box<dyn std::error::Error>> {
    let decoder = png::Decoder::new(BufReader::new(fs::File::open(input)?));
    let mut reader = decoder.read_info()?;
    let mut pixels = vec![0; reader.output_buffer_size().ok_or("sprite too large")?];
    let info = reader.next_frame(&mut pixels)?;
    assert_eq!(info.color_type, png::ColorType::Rgba);
    assert_eq!(info.bit_depth, png::BitDepth::Eight);
    let w = info.width as i32;
    let h = info.height as i32;
    // Each drawing has an independent bitstream. The runtime only decodes the
    // requested tile. Off-centre gutters follow the original ink boundaries.
    let (cut_x, cut_y) = match input.file_stem().unwrap().to_str().unwrap() {
        "master" | "seated" | "seatedWave" | "seatedWaveOut" | "cornerLeft" | "cornerRight"
        | "perchLeft" | "perchRight" | "climbCore" | "climbFlinch" | "climbDetails" => (w, h),
        "blink" => (w / 2, h),
        "masterPlay" => (580, h / 2),
        "trailWalk" => (w / 2, 624),
        _ => (w / 2, h / 2),
    };
    let temp = output.with_extension("tmp");
    let mut file = fs::File::create(&temp)?;
    let mut header = [w, h, cut_x, cut_y, 0, 0, 0, 0, 0];
    file.write_all(&[0; 36])?;
    for tile in 0..4 {
        header[4 + tile] = file.stream_position()?.try_into()?;
        let (x, r) = if tile % 2 == 0 {
            (0, cut_x)
        } else {
            (cut_x, w)
        };
        let (y, b) = if tile < 2 { (0, cut_y) } else { (cut_y, h) };
        if x == r || y == b {
            continue;
        }
        let start = &pixels[(4 * (y * w + x)) as usize..];
        let mut data = ptr::null_mut();
        let size = unsafe { WebPEncodeRGBA(start.as_ptr(), r - x, b - y, 4 * w, 96.0, &mut data) };
        assert!(size > 0, "encoding {}", input.display());
        let result = file.write_all(unsafe { slice::from_raw_parts(data, size) });
        unsafe { WebPFree(data.cast()) };
        result?;
    }
    header[8] = file.stream_position()?.try_into()?;
    file.seek(SeekFrom::Start(0))?;
    for value in header {
        file.write_all(&value.to_le_bytes())?;
    }
    drop(file);
    fs::rename(temp, output)?;
    println!("{}  {w}x{h}  {}", output.display(), header[8]);
    Ok(())
}

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<_> = env::args_os().collect();
    let out = Path::new(&args[2]);
    fs::create_dir_all(out)?;
    for entry in fs::read_dir(&args[1])? {
        let path = entry?.path();
        let name = path.file_stem().unwrap().to_str().unwrap();
        if path.extension().is_none_or(|e| e != "png") {
            continue;
        }
        let target = out.join(format!("{name}.sprite"));
        if target.exists()
            && target.metadata()?.modified()? > path.metadata()?.modified()?
            && target.metadata()?.modified()? > env::current_exe()?.metadata()?.modified()?
        {
            continue;
        }
        pack(&path, &target)?;
    }
    Ok(())
}
