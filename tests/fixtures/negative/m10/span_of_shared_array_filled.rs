#![allow(unused, non_snake_case)]
use std::sync::*;
fn run() -> i32 {
    let numbers: Arc<Box<[i32]>> = Arc::new(Box::new([1, 2]));
    numbers[1..].fill(3);
    numbers[0]
}
fn main() { std::process::exit(run()); }
