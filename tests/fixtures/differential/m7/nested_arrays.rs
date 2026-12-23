struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
use std::collections::*;
fn Total(arrays: &Vec<Box<[i32]>>) -> i32 {
    let mut total = 0;
    for array in arrays { for value in array.iter() { total += value; } total += array.len() as i32 * 1000; }
    total
}
fn main() {
    let mut arrays: Vec<Box<[i32]>> = vec![Box::new([0; 2]), Box::new([1, 2, 3])];
    arrays[0][1] = 5;
    arrays[1][0] += 1;
    print!("{}\r\n", Total(&arrays));
    arrays[0] = Box::new([0; 4]);
    print!("{}\r\n", Total(&arrays));
    let mut jagged: Box<[Option<Box<[i32]>>]> = Box::new([None, None, None, None]);
    jagged[1] = Some(Box::new([4, 5]));
    jagged[2] = Some(Box::new([0; 1]));
    jagged[2].as_mut().unwrap()[0] = 9;
    let mut sum = 0;
    for array in jagged.iter() { if let Some(array) = array { sum += array[0] * array.len() as i32; } }
    print!("{}\r\n", sum);
    jagged[2] = None;
    let moved = jagged[1].take();
    if let Some(moved) = moved { print!("{}\r\n", moved[1]); }
    let mut cube: Box<[Option<Box<[Option<Box<[i32]>>]>>]> = Box::new([None, None]);
    cube[1] = Some(Box::new([None, None, None]));
    cube[1].as_mut().unwrap()[2] = Some(Box::new([7, 8]));
    print!("{}\r\n", cube[1].as_ref().unwrap()[2].as_ref().unwrap()[1]);
    let mut lists: Box<[Option<Vec<Box<Item>>>]> = Box::new([None, None, None]);
    lists[1] = Some(vec![item(6)]);
    lists[1].as_mut().unwrap().push(item(7));
    lists[1].as_mut().unwrap()[0].Value += 1;
    let list = lists[1].as_ref().unwrap();
    print!("{}\r\n", list[0].Value + list[1].Value);
    let mut boards: HashMap<i32, Box<[Option<Box<Item>>]>> = HashMap::new();
    boards.insert(3, Box::new([None, None, None]));
    boards.get_mut(&3).unwrap()[2] = Some(item(4));
    print!("{}\r\n", boards[&3][2].as_ref().unwrap().Value);
    std::process::exit(boards[&3].len() as i32);
}
