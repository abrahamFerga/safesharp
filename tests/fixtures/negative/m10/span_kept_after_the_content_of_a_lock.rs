#![allow(unused, non_snake_case)]
use std::sync::*;
fn run() -> i32 {
    let numbers: Mutex<Box<[i32]>> = Mutex::new(Box::new([1, 2]));
    let mut content = numbers.lock().unwrap();
    let span: &mut [i32] = &mut content[..];
    *content = Box::new([0, 0, 0]);
    span[0]
}
fn main() { std::process::exit(run()); }
