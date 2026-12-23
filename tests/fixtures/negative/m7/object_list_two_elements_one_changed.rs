#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut list = vec![item(1), item(2)];
    let a = &mut list[0];
    let b = &list[1];
    a.Value = b.Value;
    return list[0].Value;
}
fn main() { std::process::exit(Run()); }
