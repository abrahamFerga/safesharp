#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut rows = Vec::new();
    let mut row = Vec::new();
    rows.push(row);
    row.push(1);
    return rows[0].len() as i32;
}
fn main() { std::process::exit(Run()); }
