#![allow(unused, non_snake_case)]
use std::sync::*;
fn part<'a>(numbers: Arc<Box<[i32]>>) -> &'a [i32] { &numbers[1..] }
fn run() -> i32 { part(Arc::new(Box::new([1, 2])))[0] }
fn main() { std::process::exit(run()); }
