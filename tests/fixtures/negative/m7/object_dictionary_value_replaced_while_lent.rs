#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut map = HashMap::from([(1, item(1))]);
    let value = &map[&1];
    map.insert(1, item(2));
    return value.Value;
}
fn main() { std::process::exit(Run()); }
