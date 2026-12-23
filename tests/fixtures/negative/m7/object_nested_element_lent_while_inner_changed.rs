#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut outer = vec![vec![item(1)]];
    let first = &outer[0][0];
    outer[0].push(item(2));
    return first.Value;
}
fn main() { std::process::exit(Run()); }
