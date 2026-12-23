#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut queue = VecDeque::new();
    queue.push_back(item(1));
    queue.push_back(item(2));
    let mut done = Vec::new();
    let mut sum = 0;
    while let Some(i) = queue.pop_front() {
        sum += i.Value;
        print!("{} ", i.Id);
        if i.Id < 10 { queue.push_back(item(i.Id * 5)); }
        if i.Id == 2 { continue; }
        done.push(i);
    }
    println!("{}", sum);
    let mut n = 0;
    while n < 2 { let Some(last) = done.pop() else { break }; print!("{} ", last.Id); n += 1; }
    println!("{}", done.len());
    return match done.pop() { Some(first) => first.Id, None => 0 };
}
fn main() { std::process::exit(Run()); }
