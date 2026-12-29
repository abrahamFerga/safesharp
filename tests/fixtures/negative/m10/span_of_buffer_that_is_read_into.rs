#![allow(unused, non_snake_case)]
fn run() -> i32 {
    use std::io::Read;
    let mut reader = match std::fs::File::open("none") { Ok(f) => f, Err(_) => return 1 };
    let mut buffer: Box<[u8]> = Box::new([0; 4]);
    let start: &[u8] = &buffer[0..2];
    let count = reader.read(&mut buffer[2..4]).unwrap_or(0);
    start[0] as i32 + count as i32
}
fn main() { std::process::exit(run()); }
