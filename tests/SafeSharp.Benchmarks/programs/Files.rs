use std::fs::File;
use std::io::{Read, Write};

const PART: usize = 65_536;

fn write(path: &str, size: u64, buffer: &mut [u8]) -> std::io::Result<()> {
    let mut file = File::create(path)?;
    let mut written = 0u64;
    while written < size {
        let count = std::cmp::min(PART as u64, size - written) as usize;
        buffer[0] = written as u8;
        file.write_all(&buffer[..count])?;
        written += PART as u64;
    }
    Ok(())
}

fn read(path: &str, buffer: &mut [u8]) -> std::io::Result<i64> {
    let mut file = File::open(path)?;
    let mut sum = 0i64;
    loop {
        let count = file.read(buffer)?;
        if count == 0 { return Ok(sum); }
        sum += count as i64 + buffer[0] as i64 + buffer[count - 1] as i64;
    }
}

fn program() -> i32 {
    let mut kind = String::new();
    std::io::stdin().read_line(&mut kind).unwrap();
    let mut folder = String::new();
    std::io::stdin().read_line(&mut folder).unwrap();
    let folder = folder.trim_end_matches(['\r', '\n']);
    let mut buffer: Vec<u8> = (0..PART).map(|i| (i * 7) as u8).collect();
    let (files, size) = if kind.trim() == "large" { (1, 512 * 1024 * 1024) } else { (5_000, 4_000) };
    let mut sum = 0;
    for i in 0..files { write(&format!("{folder}{i}"), size, &mut buffer).unwrap(); }
    for i in 0..files { sum += read(&format!("{folder}{i}"), &mut buffer).unwrap(); }
    print!("{sum}{}", if cfg!(windows) { "\r\n" } else { "\n" });
    42
}
