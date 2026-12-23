#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut map = HashMap::from([(1, item(1))]);
    for (key, value) in &map {
        map.remove(key);
    }
    return map.len() as i32;
}
fn main() { std::process::exit(Run()); }
