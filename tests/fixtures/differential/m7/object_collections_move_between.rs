#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Next(queue: &mut VecDeque<Box<Item>>) -> Box<Item> { queue.pop_front().unwrap() }
fn Append(list: &mut Vec<Box<Item>>, item: Box<Item>) { list.push(item); }
fn Run() -> i32 {
    let mut queue = VecDeque::new();
    let mut stack = Vec::new();
    let mut list = Vec::new();
    let mut map = BTreeMap::new();
    for i in 1..=8 { queue.push_back(item(i)); }
    while queue.len() > 5 { stack.push(queue.pop_front().unwrap()); }
    list.push(stack.pop().unwrap());
    Append(&mut list, stack.pop().unwrap());
    list.push(Next(&mut queue));
    list[0] = queue.pop_front().unwrap();
    list.insert(1, stack.pop().unwrap());
    map.insert(1, queue.pop_front().unwrap());
    map.insert(2, Next(&mut queue));
    map.insert(2, queue.pop_front().unwrap());
    for i in &list { print!("{} ", i.Id); }
    println!();
    for i in map.values() { print!("{} ", i.Id); }
    println!();
    return (queue.len() + stack.len()) as i32;
}
fn main() { std::process::exit(Run()); }
