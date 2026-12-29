#![allow(unused, non_snake_case)]
use std::sync::*;
fn rest(text: &Arc<String>) -> &str { &text[1..] }
fn run() -> i32 { rest(&Arc::new(String::from("text"))).len() as i32 - 3 }
fn main() { std::process::exit(run()); }
