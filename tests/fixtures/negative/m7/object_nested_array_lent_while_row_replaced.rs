#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut arrays: Vec<Box<[i32]>> = vec![Box::new([0])];
    let first = &mut arrays[0][0];
    arrays[0] = Box::new([0, 0]);
    return *first;
}
fn main() { std::process::exit(Run()); }
