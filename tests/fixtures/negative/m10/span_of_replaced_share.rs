#![allow(unused, non_snake_case)]
use std::sync::*;
fn run() -> i32 {
    let mut numbers: Arc<Box<[i32]>> = Arc::new(Box::new([1, 2]));
    let span: &[i32] = &numbers[..];
    numbers = Arc::new(Box::new([0, 0, 0]));
    span.len() as i32
}
fn main() { std::process::exit(run()); }
