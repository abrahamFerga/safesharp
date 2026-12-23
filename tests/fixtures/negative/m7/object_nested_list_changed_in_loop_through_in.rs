#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Change(outer: &Vec<Vec<Box<Item>>>) { for items in outer { for item in items { item.Value += 1; } } }
fn Run() -> i32 {
    let mut outer = vec![vec![item(1)]];
    Change(&outer);
    return outer[0][0].Value;
}
fn main() { std::process::exit(Run()); }
