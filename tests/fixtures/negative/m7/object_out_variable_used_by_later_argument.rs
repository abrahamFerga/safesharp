#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Two(i: &mut Option<Box<Item>>, value: i32) -> i32 { *i = Some(item(value)); value }
fn Run() -> i32 {
    let mut p = Some(item(1));
    let r = &mut p;
    let v = p.as_ref().unwrap().Value;
    return Two(r, v);
}
fn main() { std::process::exit(Run()); }
