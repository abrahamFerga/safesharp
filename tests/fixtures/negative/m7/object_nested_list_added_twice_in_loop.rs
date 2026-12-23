#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut rows = Vec::new();
    let row: Vec<i32> = Vec::new();
    for i in 0..2 {
        rows.push(row);
    }
    return rows.len() as i32;
}
fn main() { std::process::exit(Run()); }
