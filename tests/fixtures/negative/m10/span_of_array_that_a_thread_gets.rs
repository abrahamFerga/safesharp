#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut numbers: Box<[i32]> = Box::new([1, 2]);
    let span: &[i32] = &numbers[..];
    let worker = std::thread::spawn(move || numbers.fill(0));
    let first = span[0];
    worker.join().unwrap();
    first
}
fn main() { std::process::exit(run()); }
