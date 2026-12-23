#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Copy(from: &Option<Box<Item>>, to: &mut Option<Box<Item>>) -> i32 { *to = Some(item(2)); from.as_ref().unwrap().Value }
fn Run() -> i32 {
    let mut p = Some(item(1));
    let a = &p;
    return Copy(a, &mut p);
}
fn main() { std::process::exit(Run()); }
